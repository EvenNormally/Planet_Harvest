using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    public class FinalePlayTests
    {
        [UnityTest]
        public IEnumerator SettingsOpenWithF10ApplyAtOnceAndEndingShowsStatistics()
        {
#if UNITY_EDITOR
            bool previousBackground = Application.runInBackground;
            var previousBehavior = InputSystem.settings.backgroundBehavior;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var previousRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var previousLanguage = Localization.Language;
            UI.SettingsPanel touched = null;
            var storedLanguage = previousLanguage;
            float storedVolume = .8f;
            try
            {
                yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
                yield return new WaitForSeconds(.4f);
                var mining = Object.FindFirstObjectByType<EarthMining>();
                var hud = mining.GetComponent<EarthHud>();
                yield return Press(keyboard, Key.F10);
                Assert.AreEqual(FieldMenu.Settings, mining.Menu);
                var settings = hud.Settings;
                var before = settings.Settings.language;
                touched = settings;
                storedLanguage = before;
                storedVolume = settings.Settings.masterVolume;
                settings.ToggleLanguage();
                Assert.AreNotEqual(before, settings.Settings.language, "Toggling switches the language.");
                Assert.AreEqual(settings.Settings.language, Localization.Language);
                settings.Settings.masterVolume = .4f;
                settings.Apply(false);
                Assert.AreEqual(.4f, AudioListener.volume, 1e-5);
                yield return Press(keyboard, Key.Escape);
                Assert.AreEqual(FieldMenu.Closed, mining.Menu);

                StringAssert.Contains(Localization.Text("finale.scannerLocked"), mining.Scan());

                // Fresh planet: far from the mined-share goal, so no finale starts by itself.
                Assert.Less(mining.MinedFraction, Progression.ExpeditionEnding.MinedThreshold);
                Assert.Greater(mining.ProtectedSolidCells, 0, "The elevator keep-out holds solid cells that never count.");
                Assert.IsFalse(mining.FinaleDone);

                mining.ShowEnding();
                Assert.AreEqual(FieldMenu.Ending, mining.Menu);
                yield return null;
                Assert.IsTrue(GameObject.Find("Endsequenz").activeInHierarchy);
                string described = hud.Ending.Describe(mining.Elevator.Freight, mining.MeasureProgress(0), 3725);
                StringAssert.Contains("Credits", described);
                StringAssert.Contains(Localization.Text("finale.mined"), described);
                yield return Press(keyboard, Key.Escape);
                Assert.AreEqual(FieldMenu.Closed, mining.Menu);
            }
            finally
            {
                // The toggle writes settings.json; put the stored language back so later tests keep their language.
                if (touched)
                {
                    touched.Settings.language = storedLanguage;
                    touched.Settings.masterVolume = storedVolume;
                    touched.Apply(true);
                }
                Localization.Language = previousLanguage;
                AudioListener.volume = 1;
                InputSystem.RemoveDevice(keyboard);
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = previousRouting;
                InputSystem.settings.backgroundBehavior = previousBehavior;
                Application.runInBackground = previousBackground;
#endif
            }
        }

        [UnityTest]
        public IEnumerator FinaleCutsceneRunsToTheEndingScreenAndLeavesAnEmptyHeartChamber()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.4f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var view = Camera.main;
            Assert.IsNotNull(view);
            var restPosition = view.transform.localPosition;
            var restRotation = view.transform.localRotation;

            mining.StartFinale();
            Assert.IsTrue(mining.FinaleDone);
            Assert.IsTrue(mining.Finale.Playing);
            Assert.AreEqual(FieldMenu.Cutscene, mining.Menu);
            yield return null;
            Assert.IsNotNull(GameObject.Find("Finale"), "Ship, heart, beam and light stand on their own stage.");
            Assert.IsNotNull(GameObject.Find("Planetenherz"));
            Assert.IsNotNull(GameObject.Find("Finale-Overlay"));
            Assert.IsNull(GameObject.Find("Spielanzeige"), "The HUD rests during the cutscene.");
            Assert.AreEqual(Camera.main, view, "The player camera is borrowed, Camera.main stays valid.");

            float until = Time.realtimeSinceStartup + 1;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.Less((int)mining.Finale.Sequence.Phase, (int)Progression.FinalePhase.Fade);
            Assert.Greater(mining.Finale.Sequence.TotalElapsed, .5f, "The timeline runs in unscaled time.");

            mining.Finale.Skip();
            Assert.AreEqual(Progression.FinalePhase.Fade, mining.Finale.Sequence.Phase);
            float deadline = Time.realtimeSinceStartup + Progression.FinaleSequence.FadeSeconds + 3;
            // The timeline advances at most 0.1 s per frame (hitch guard): an unfocused editor with few frames per second
            // needs frames, not only wall-clock time.
            int frames = 0, neededFrames = Mathf.CeilToInt(Progression.FinaleSequence.FadeSeconds / .1f) + 30;
            while (mining.Menu != FieldMenu.Ending && (Time.realtimeSinceStartup < deadline || frames < neededFrames))
            {
                frames++;
                yield return null;
            }
            Assert.AreEqual(FieldMenu.Ending, mining.Menu, "The fade ends on the ending screen.");
            Assert.IsFalse(mining.Finale.Playing);
            yield return null;
            Assert.IsNull(GameObject.Find("Finale"), "The stage is cleaned up.");
            Assert.IsTrue(mining.Finale.AftermathShown, "The empty heart chamber stays.");
            Assert.AreEqual(restPosition, view.transform.localPosition);
            Assert.AreEqual(restRotation, view.transform.localRotation);
            Assert.IsTrue(GameObject.Find("Endsequenz").activeInHierarchy);

            // Continue: free roam; the finale does not start again and a loaded unfinished state clears the chamber.
            mining.CloseMenu();
            until = Time.realtimeSinceStartup + 1.3f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(FieldMenu.Closed, mining.Menu);
            Assert.IsFalse(mining.Finale.Playing);
            mining.RestoreFinale(false);
            yield return null;
            Assert.IsFalse(mining.FinaleDone);
            Assert.IsFalse(mining.Finale.AftermathShown);
        }

        private static IEnumerator Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }
    }
}
