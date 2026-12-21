using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.TestWorld;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The test world as a whole (scene PlanetHarvest_Testgelaende): the bootstrap loads the real planet scene with the
    /// small test planet, every station stands without a refusal and has a sign, the window opens, the player's saves stay
    /// untouched. Run on its own with a filter; no full PlayMode run.
    /// </summary>
    public class TestGroundPlayTests
    {
        [TearDown]
        public void End() => TestWorldDriver.End();

        /// <summary>Every expedition save file of the player (slot, autosave, backups) with its size and write time.</summary>
        private static Dictionary<string, (long, System.DateTime)> Saves() =>
            Directory.Exists(SaveSlots.Folder)
                ? Directory.GetFiles(SaveSlots.Folder, "expedition*").ToDictionary(f => f, f => (new FileInfo(f).Length, File.GetLastWriteTimeUtc(f)))
                : new Dictionary<string, (long, System.DateTime)>();

        [UnityTest, Timeout(300000)]
        public IEnumerator TheTestWorldBuildsEveryStationWithSignsAndWindowAndSavesOnlyInItsOwnFolder()
        {
            var savesBefore = Saves();
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var director = TestWorldDriver.Director;
            TestContext.WriteLine(director.Summary());
            Assert.IsTrue(DeveloperMode.Tainted, "a developer session");
            Assert.IsEmpty(director.Notes, "nothing was refused while unlocking");
            foreach (var station in director.Stations)
                Assert.IsEmpty(station.Notes, "station " + station.Id + ": " + string.Join(" | ", station.Notes));
            Assert.LessOrEqual(director.MastCount, StationBudget.MastLimit, "masts stay in the limit of the game");
            for (int v = 0; v < VehicleBay.Count; v++) Assert.IsTrue(miner.Vehicles.Owned((VehicleKind)v), (VehicleKind)v + " owned");

            Assert.AreEqual(director.Stations.Count, director.Signs.Count, "one sign per station");
            Vector3 centre = miner.Planet.transform.position;
            foreach (var station in director.Stations)
            {
                var sign = director.Signs.First(s => s.Station == station);
                StringAssert.StartsWith(station.Id + "  ", sign.Text);
                Assert.IsFalse(sign.Text.Contains("testworld."), "the sign of " + station.Id + " shows a name");
                Vector3 up = (sign.transform.position - centre).normalized;
                Assert.Less(Vector3.Angle(sign.transform.up, up), .1f, "the sign stands radially upright");
                Assert.IsTrue(director.Teleport(station), station.Id + " teleport");
                Vector3 feet = miner.transform.position - centre;
                Assert.Less(Vector3.Angle(miner.transform.up, feet), 1, "the player arrives radially upright at " + station.Id);
            }

            var panel = miner.GetComponent<TestGroundPanel>();
            Assert.IsTrue(panel, "the panel is attached");
            yield return game.Press(UnityEngine.InputSystem.Key.F8);
            Assert.IsTrue(panel.Open, "F8 opens the panel");
            foreach (var station in director.Stations)
            {
                panel.Selected = station.Id;
                yield return null;
            }
            yield return game.Press(UnityEngine.InputSystem.Key.F8);
            Assert.IsFalse(panel.Open, "F8 closes it again");

            // A foreign path is refused, the player's files stay as they were.
            string probe = Path.Combine(Application.temporaryCachePath, "testground-probe.json.gz");
            if (File.Exists(probe)) File.Delete(probe);
            miner.Crew.Save(probe);
            Assert.IsTrue(miner.Crew.LastFailed, "a save outside the folder is refused");
            Assert.AreEqual("testworld.foreignSave", miner.Crew.FailureReason);
            Assert.IsFalse(File.Exists(probe), "no file is written");
            miner.Crew.Load(probe);
            Assert.AreEqual("testworld.foreignSave", miner.Crew.FailureReason, "loading from outside is refused");
            Assert.AreEqual(Path.GetFullPath(TestGround.SaveFolder), Path.GetFullPath(Path.GetDirectoryName(miner.Crew.SavePath)));
            yield return null;
            var savesAfter = Saves();
            CollectionAssert.AreEquivalent(savesBefore.Keys, savesAfter.Keys, "no save file appeared or vanished");
            foreach (var entry in savesBefore) Assert.AreEqual(entry.Value, savesAfter[entry.Key], entry.Key + " untouched");
            Assert.IsEmpty(director.CheckBalance(), "the material balance of the world is right");

            Object.Destroy(TestGround.Current.gameObject);
            yield return null;
            Assert.IsFalse(TestGround.Active, "ending the test world lifts the save folder");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheTestGroundSceneLoadsTheTestWorldWithoutTitleAndBuildsTheStations()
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
            Assert.IsTrue(TestGround.Current.Director.OnTestWorld, "on the test planet");
            var miner = Object.FindFirstObjectByType<EarthMining>();
            Assert.AreNotEqual(FieldMenu.Title, miner.Menu, "no title screen");
            Assert.IsFalse(GameBoot.ShowTitle);
            TestContext.WriteLine(TestGround.Current.Director.Summary());
#else
            Assert.Ignore("editor only");
            yield break;
#endif
        }
    }
}
