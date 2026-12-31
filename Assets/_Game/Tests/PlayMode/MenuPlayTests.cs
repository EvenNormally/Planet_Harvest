using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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

        /// <summary>The crew stands on a page of the pause window; Esc leads back to the list before it closes the menu.</summary>
        [UnityTest]
        public IEnumerator PauseShowsTheCrewOnItsOwnPage()
        {
            GameBoot.ShowTitle = false;
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var previous = Localization.Language;
            var cut = new List<string>();
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    mining.OpenMenu(FieldMenu.Pause);
                    yield return null;
                    yield return null;
                    Assert.AreEqual(GameDriver.Require("Pause:Weiter"), EventSystem.current.currentSelectedGameObject, "resume has the focus");
                    Assert.IsNull(GameDriver.Find("Adresse"), "the crew is not on the first page");
                    FindCut("Pause", cut);

                    GameDriver.Click("Pause:Mehrspieler");
                    yield return null;
                    Assert.AreEqual("127.0.0.1", GameDriver.Require("Adresse").GetComponent<TMP_InputField>().text);
                    Assert.IsNotNull(GameDriver.Find("Crew:Beitreten"));
                    Assert.IsNotNull(GameDriver.Find("Crew:Hosten"));
                    Assert.IsNull(GameDriver.Find("Pause:Weiter"));
                    FindCut("Pause", cut);

                    Assert.IsTrue(CasingBack.Handle(), "Esc closes the page first");
                    yield return null;
                    Assert.AreEqual(FieldMenu.Pause, mining.Menu);
                    Assert.IsNotNull(GameDriver.Find("Pause:Weiter"));

                    // Closed with its page open, the menu starts at the list again.
                    GameDriver.Click("Pause:Mehrspieler");
                    yield return null;
                    GameDriver.Click(CasingFrame.CloseName);
                    yield return null;
                    Assert.AreEqual(FieldMenu.Closed, mining.Menu);
                    Assert.IsFalse(CasingBack.Handle(), "nothing is left over the windows");
                }
                Assert.IsEmpty(cut, string.Join("\n", cut));
            }
            finally
            {
                Localization.Language = previous;
                Time.timeScale = 1;
            }
        }

        /// <summary>Settings: focus on opening, lists instead of clicking through, the rare ones on their page; choices apply at once.</summary>
        [UnityTest]
        public IEnumerator SettingsPickFromListsAndKeepTheRareOnesOnAPage()
        {
            GameBoot.ShowTitle = false;
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var panel = mining.GetComponent<EarthHud>().Settings;
            // The panel writes settings.json; in the interactive editor that is the player's real file.
            string path = panel.SettingsPath;
            byte[] file = File.Exists(path) ? File.ReadAllBytes(path) : null;
            string stored = JsonUtility.ToJson(panel.Settings);
            var previous = Localization.Language;
            var cut = new List<string>();
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    if (panel.Settings.language != language) panel.ToggleLanguage();
                    mining.OpenMenu(FieldMenu.Settings);
                    yield return null;
                    yield return null;
                    Assert.AreEqual(GameDriver.Require("Einstellung:Lautstärke"), EventSystem.current.currentSelectedGameObject, "the first control has the focus");
                    Assert.IsNull(GameDriver.Find("Einstellung:Autospeichern"), "rare settings stand on their page");
                    FindCut("Einstellungen", cut);

                    var frame = GameDriver.Require("Einstellung:Bildrate").GetComponent<CasingDropdown>();
                    frame.Open();
                    yield return null;
                    Assert.IsTrue(frame.IsOpen);
                    FindCut("Einstellungen", cut);
                    frame.Pick(2);
                    Assert.IsFalse(frame.IsOpen);
                    Assert.AreEqual(FramePacing.Choices[2], panel.Settings.frameLimit);

                    GameDriver.Click("Einstellungen:Erweitert");
                    yield return null;
                    var autosave = GameDriver.Require("Einstellung:Autospeichern").GetComponent<CasingDropdown>();
                    autosave.Open();
                    Assert.IsTrue(CasingBack.Handle(), "Esc closes the list first");
                    Assert.IsFalse(autosave.IsOpen);
                    autosave.Open();
                    autosave.Pick(3);
                    Assert.AreEqual(AutosavePolicy.Choices[3], panel.Settings.autosaveMinutes);
                    bool bloom = panel.Settings.bloom;
                    GameDriver.Click("Einstellung:Leuchteffekte");
                    Assert.AreNotEqual(bloom, panel.Settings.bloom);
                    yield return null;
                    FindCut("Einstellungen", cut);

                    Assert.IsTrue(CasingBack.Handle(), "then the page");
                    yield return null;
                    Assert.AreEqual(FieldMenu.Settings, mining.Menu);
                    GameDriver.Click("Einstellungen:Schließen");
                    yield return null;
                    Assert.AreEqual(FieldMenu.Closed, mining.Menu);
                }
                Assert.IsEmpty(cut, string.Join("\n", cut));
            }
            finally
            {
                JsonUtility.FromJsonOverwrite(stored, panel.Settings);
                panel.Apply(false);
                if (file != null) File.WriteAllBytes(path, file);
                else File.Delete(path);
                Localization.Language = previous;
                Time.timeScale = 1;
            }
        }

        /// <summary>Texts of a window that do not fit their place.</summary>
        private static void FindCut(string window, List<string> cut)
        {
            foreach (var label in GameDriver.Require(window).GetComponentsInChildren<TMP_Text>())
            {
                if (!label.enabled || string.IsNullOrWhiteSpace(label.text)) continue;
                label.ForceMeshUpdate();
                if (label.isTextOverflowing || label.isTextTruncated)
                    cut.Add($"{Localization.Language} {window}: \"{label.text}\" ({label.transform.parent.parent.name}/{label.name})");
            }
        }
    }
}
