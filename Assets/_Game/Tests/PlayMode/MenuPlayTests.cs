using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    public class MenuPlayTests
    {
        [UnityTest]
        public IEnumerator TitleThenPauseFreezeSoloTimeAndReturnToPlay()
        {
            GameBoot.ShowTitle = true;
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var player = mining.GetComponent<RadialPlayer>();
            try
            {
                Assert.AreEqual(FieldMenu.Title, mining.Menu, "Boot flag opens the title screen");
                Assert.IsFalse(GameBoot.ShowTitle, "Flag is consumed once");
                Assert.AreEqual(0, Time.timeScale);
                Assert.IsFalse(player.Captured);

                mining.CloseMenu();
                Assert.AreEqual(1, Time.timeScale);
                Assert.IsTrue(player.Captured);

                mining.OpenMenu(FieldMenu.Pause);
                Assert.AreEqual(0, Time.timeScale, "Solo pause freezes the world");
                Assert.IsFalse(player.Captured);
                mining.CloseMenu();
                Assert.AreEqual(1, Time.timeScale);
            }
            finally
            {
                GameBoot.ShowTitle = false;
                Time.timeScale = 1;
            }
        }

        [UnityTest]
        public IEnumerator PlanetSceneOpenedDirectlyStartsInGameplay()
        {
            GameBoot.ShowTitle = false;
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var mining = Object.FindFirstObjectByType<EarthMining>();
            Assert.AreEqual(FieldMenu.Closed, mining.Menu);
            Assert.AreEqual(1, Time.timeScale);
        }
    }
}
