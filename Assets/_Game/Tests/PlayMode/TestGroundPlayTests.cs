using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The test ground (scene PlanetHarvest_Testgelaende): attached to the loaded planet scene like the bootstrap does
    /// after its scene load, it builds every station through the real game systems, sets a courier flying, starts the
    /// robots and never saves or loads. Run on its own with a filter; no full PlayMode run.
    /// </summary>
    public class TestGroundPlayTests
    {
        [TearDown]
        public void End()
        {
            if (TestGround.Current) Object.Destroy(TestGround.Current.gameObject);
            GameDriver.DisposeCurrent();
        }

        private static string SaveFolder => Application.isBatchMode ? Application.temporaryCachePath : Application.persistentDataPath;

        /// <summary>Every expedition save file (slot, autosave, backups) with its size and write time.</summary>
        private static Dictionary<string, (long, System.DateTime)> Saves() =>
            Directory.Exists(SaveFolder)
                ? Directory.GetFiles(SaveFolder, "expedition*").ToDictionary(f => f, f => (new FileInfo(f).Length, File.GetLastWriteTimeUtc(f)))
                : new Dictionary<string, (long, System.DateTime)>();

        private static long AtElevator(Progression.EarthFreight freight, MaterialId material) =>
            freight.Container(material).Amount + freight.Delivered(material) + (freight.Flying == material ? freight.InFlight : 0);

        [UnityTest, Timeout(300000)]
        public IEnumerator TheTestGroundBuildsEveryStationSendsACourierAndNeverSaves()
        {
            var savesBefore = Saves();
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var ground = TestGround.Attach();
            Assert.IsTrue(TestGround.Active, "the test ground is active from the start");
            for (float end = Time.realtimeSinceStartup + 30; Time.realtimeSinceStartup < end && !ground.Ready;) yield return null;
            var scenario = ground.Scenario;
            Assert.IsNotNull(scenario, "the stations were built");
            TestContext.WriteLine(scenario.Summary());
            Assert.IsTrue(ground.Ready, "the stations stand");
            Assert.IsTrue(DeveloperMode.Tainted, "a developer session");
            var panel = miner.GetComponent<TestGroundPanel>();
            Assert.IsTrue(panel, "the panel is attached");
            yield return game.Press(UnityEngine.InputSystem.Key.F8);
            Assert.IsTrue(panel.Open, "F8 opens the panel");
            yield return game.Press(UnityEngine.InputSystem.Key.F8);
            Assert.IsFalse(panel.Open, "F8 closes it again");

            // Every listed building kind stands.
            var ledger = miner.Buildings.Ledger;
            var kinds = new HashSet<BuildingKind>();
            for (int i = 0; i < ledger.Count; i++) kinds.Add(ledger[i].Kind);
            foreach (var kind in new[] { BuildingKind.Buffer, BuildingKind.Sorter, BuildingKind.Merger, BuildingKind.DroneSender,
                         BuildingKind.DroneReceiver, BuildingKind.Depot, BuildingKind.Workshop, BuildingKind.Hangar,
                         BuildingKind.Teleporter, BuildingKind.Survey, BuildingKind.PumpHub })
                Assert.IsTrue(kinds.Contains(kind), kind + " stands");

            // Chains: into the buffer, buffer to the stone port, into the sorter, sorter B to the soil port, two into the merger.
            Assert.IsNotNull(scenario.IntoBuffer, "chain into the buffer");
            Assert.AreEqual(scenario.BufferId, scenario.IntoBuffer.EndpointId);
            Assert.IsNotNull(scenario.BufferToPort, "chain from the buffer");
            Assert.AreEqual(scenario.StonePort, scenario.BufferToPort.Port);
            Assert.IsNotNull(scenario.IntoSorter, "chain into the sorter");
            Assert.AreEqual(scenario.SorterId, scenario.IntoSorter.EndpointId, "the sorter is coupled to its chain");
            Assert.IsNotNull(scenario.SoilToPort, "sorter outlet B to the soil port");
            Assert.AreEqual(scenario.SoilPort, scenario.SoilToPort.Port);
            Assert.IsNotNull(scenario.StoneToMerger, "sorter outlet A to the merger");
            Assert.AreEqual(scenario.MergerId, scenario.StoneToMerger.EndpointId);
            Assert.IsNotNull(scenario.IntoMerger, "second chain into the merger");
            Assert.AreEqual(scenario.MergerId, scenario.IntoMerger.EndpointId);
            var sorter = ledger.Find(scenario.SorterId);
            Assert.AreEqual(SorterMode.Filter, SorterRules.Mode(sorter.Config, 0));
            Assert.AreEqual(SorterRules.Bit(MaterialId.Stone), SorterRules.Mask(sorter.Config, 0), "A sorts stone");
            Assert.AreEqual(SorterRules.Bit(MaterialId.Soil), SorterRules.Mask(sorter.Config, 1), "B sorts soil");
            Assert.AreEqual(scenario.ReceiverId, CourierRules.Target(ledger.Find(scenario.SenderId).Config), "the courier route");

            // Robots of every type, vehicles owned, every station in reach of the base.
            Assert.GreaterOrEqual(miner.Precision.Count, 1, "precision robot");
            Assert.GreaterOrEqual(miner.Sweepers.Count, 1, "area sweeper");
            Assert.GreaterOrEqual(miner.Fleet.Count, 1, "giant robot");
            for (int v = 0; v < VehicleBay.Count; v++) Assert.IsTrue(miner.Vehicles.Owned((VehicleKind)v), (VehicleKind)v + " owned");
            Vector3 elevator = miner.Elevator.transform.position;
            foreach (var site in scenario.Sites)
            {
                Assert.IsTrue(site.Placed, site.Station + " placed");
                float distance = Vector3.Distance(miner.Planet.transform.TransformPoint(site.Anchor), elevator);
                Assert.Less(distance, 150, site.Station + " within 150 m of the base");
                Assert.IsTrue(scenario.Teleport(site.Station), site.Station + " teleport");
            }

            // A courier takes off, stone reaches the stone port through the buffer.
            var freight = miner.Elevator.Freight;
            var buffer = ledger.Find(scenario.BufferId);
            long stone = AtElevator(freight, MaterialId.Stone), soil = AtElevator(freight, MaterialId.Soil);
            long stored = buffer.Content.AmountOf(MaterialId.Stone) + scenario.IntoBuffer.Chain.Hopper.AmountOf(MaterialId.Stone);
            Assert.Greater(stored, 0, "the buffer and its hopper are filled");
            bool flying = false;
            for (float end = Time.time + 40; Time.time < end && !(flying && AtElevator(freight, MaterialId.Stone) > stone);)
            {
                flying |= ledger.Couriers.Any(c => c.Phase == CourierPhase.Out);
                yield return new WaitForSeconds(.25f);
            }
            Assert.IsTrue(flying, "a courier drone flies to the receiver");
            Assert.Greater(AtElevator(freight, MaterialId.Stone), stone, "stone from the buffer reaches the stone port");
            Assert.Less(buffer.Content.AmountOf(MaterialId.Stone) + scenario.IntoBuffer.Chain.Hopper.AmountOf(MaterialId.Stone), stored,
                "the stone left the buffer station");
            TestContext.WriteLine($"stone +{(AtElevator(freight, MaterialId.Stone) - stone) / GameDriver.Unit} m³, soil +{(AtElevator(freight, MaterialId.Soil) - soil) / GameDriver.Unit} m³");

            // Saving and loading are refused; nothing is written.
            string probe = Path.Combine(Application.temporaryCachePath, "testground-probe.json.gz");
            if (File.Exists(probe)) File.Delete(probe);
            miner.Crew.Save();
            Assert.IsTrue(miner.Crew.LastFailed, "the save is refused");
            Assert.AreEqual("testground.noSave", miner.Crew.FailureReason);
            miner.Crew.Save(probe);
            Assert.IsFalse(File.Exists(probe), "no file is written");
            miner.Crew.Load();
            Assert.AreEqual("testground.noLoad", miner.Crew.FailureReason, "loading is refused");
            yield return null;
            var savesAfter = Saves();
            CollectionAssert.AreEquivalent(savesBefore.Keys, savesAfter.Keys, "no save file appeared or vanished");
            foreach (var entry in savesBefore) Assert.AreEqual(entry.Value, savesAfter[entry.Key], entry.Key + " untouched");

            Object.Destroy(ground.gameObject);
            yield return null;
            Assert.IsFalse(TestGround.Active, "ending the test ground lifts the save block");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheTestGroundSceneLoadsThePlanetWithoutTitleAndBuildsTheStations()
        {
#if UNITY_EDITOR
            using var game = new GameDriver();
            // The scene is not in the build list (editor tool): loaded like the editor's Play button does.
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Game/Scenes/PlanetHarvest_Testgelaende.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            Assert.IsTrue(TestGround.Active, "the bootstrap marks the test ground");
            for (float end = Time.realtimeSinceStartup + 60; Time.realtimeSinceStartup < end && !(TestGround.Current && TestGround.Current.Ready);)
                yield return null;
            Assert.IsTrue(TestGround.Current && TestGround.Current.Ready, "the planet scene loaded and the stations stand");
            Assert.AreEqual(GameBoot.PlanetScene, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, "the real planet scene runs");
            var miner = Object.FindFirstObjectByType<EarthMining>();
            Assert.AreNotEqual(FieldMenu.Title, miner.Menu, "no title screen");
            Assert.IsFalse(GameBoot.ShowTitle);
            TestContext.WriteLine(TestGround.Current.Scenario.Summary());
#else
            Assert.Ignore("editor only");
            yield break;
#endif
        }
    }
}
