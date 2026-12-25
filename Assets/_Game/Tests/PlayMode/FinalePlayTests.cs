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
            // The panel writes settings.json; in the interactive editor that is the player's real file. Its exact bytes
            // come back afterwards (a rewrite would also add fields that are new since the file was written).
            string settingsPath = null;
            byte[] settingsFile = null;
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
                settingsPath = settings.SettingsPath;
                settingsFile = System.IO.File.Exists(settingsPath) ? System.IO.File.ReadAllBytes(settingsPath) : null;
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
                // #531: nothing under the cannon is protected; only a teleporter on the ground has a foundation.
                if (mining.PadOnDeck) Assert.AreEqual(0, mining.ProtectedSolidCells, "No cell is kept from mining.");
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
                if (settingsPath != null)
                {
                    if (settingsFile != null) System.IO.File.WriteAllBytes(settingsPath, settingsFile);
                    else System.IO.File.Delete(settingsPath);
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
            Assert.IsNotNull(GameObject.Find("Finale"), "Heart, effects and light stand on their own stage.");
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
            // The player writes the eyes' world rotation every frame; the local one is derived and carries float noise.
            Assert.Less(Quaternion.Angle(restRotation, view.transform.localRotation), .01f, "the view is back where the player looks");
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

        /// <summary>
        /// Every phase of the scene in turn: the cannon plays its own firing sequence along it and is left at rest, nothing
        /// of the freight moves, and the camera leaves the player and comes back.
        /// </summary>
        [UnityTest]
        public IEnumerator TheCannonFiresTheHeartPhaseByPhaseAndRestsAfterwards()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.4f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var view = Camera.main;
            var restPosition = view.transform.localPosition;
            float far = view.farClipPlane;
            var cannon = mining.Elevator;
            int arrivals = cannon.Freight.Arrivals, blasts = 0;
            cannon.ShotFired += () => blasts++;
            mining.RehearseFinale();
            Assert.IsTrue(mining.Finale.Playing);
            var sequence = mining.Finale.Sequence;
            for (var phase = Progression.FinalePhase.Clamp; phase <= Progression.FinalePhase.Fade; phase++)
            {
                // The start of the phase, and a moment inside it.
                sequence.Advance(Mathf.Max(0, Progression.FinaleSequence.StartOf(phase) - sequence.TotalElapsed) + .01f);
                Assert.AreEqual(phase, sequence.Phase);
                for (int i = 0; i < 6; i++) yield return null;
                if (phase == Progression.FinalePhase.Overload)
                    Assert.AreEqual(Logistics.FiringPhase.Charge, cannon.Firing.Phase, "The cannon charges with the overload.");
                if (phase == Progression.FinalePhase.Shot) Assert.AreEqual(1, blasts, "The shot itself, once.");
                if (phase == Progression.FinalePhase.Flight)
                    Assert.Greater(Vector3.Distance(view.transform.position, cannon.MuzzlePoint), 60, "The camera follows the heart into space.");
            }
            mining.Finale.Skip();
            yield return null;
            yield return null;
            Assert.IsFalse(mining.Finale.Playing);
            Assert.IsFalse(cannon.Staged);
            Assert.IsFalse(cannon.Firing.Active, "The cannon rests.");
            Assert.AreEqual(1, blasts);
            Assert.AreEqual(arrivals, cannon.Freight.Arrivals);
            Assert.AreEqual(restPosition, view.transform.localPosition);
            Assert.AreEqual(far, view.farClipPlane);
            Assert.IsFalse(mining.Finale.AftermathShown, "A rehearsal leaves the heart where it is.");
        }

        /// <summary>
        /// Finale feeling (ENTSCHEIDUNGEN.md #126): a crossed quota threshold brings the elevator's toast with the missing
        /// planetary mass, from 95 % on with a view shake; a visible jump makes the planet gauge pulse; a loaded world only
        /// reseeds. The quota is fed in directly: mining half a planet in a test would take hours.
        /// </summary>
        [UnityTest]
        public IEnumerator ElevatorCommentsQuotaThresholdsWithToastShakeAndPulse()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.4f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var hud = mining.GetComponent<EarthHud>();
            var view = Camera.main.transform;
            try
            {
                Assert.Less(mining.MinedFraction, .25, "Fresh planet.");
                // Within one frame: the HUD's own refresh (LateUpdate) cannot step in between.
                hud.ObserveQuota(mining.MinedFraction);
                hud.ObserveQuota(.5001);
                Assert.IsTrue(hud.Toasts.Holds(Comment(1, .5001)), "One comment, the highest threshold crossed (50 %).");
                Assert.IsFalse(hud.Toasts.Holds(Comment(0, .5001)));
                Assert.IsFalse(ViewShake.Active, "No shake before the final stretch.");
                Assert.Greater(hud.QuotaPulse, 0, "The quota jumped visibly.");

                var rest = view.localPosition;
                hud.ObserveQuota(.5001);
                hud.ObserveQuota(.9501);
                Assert.IsTrue(hud.Toasts.Holds(Comment(4, .9501)));
                Assert.IsTrue(ViewShake.Active, "From 95 % on the view shakes.");
                bool moved = false;
                for (int i = 0; i < 10; i++)
                {
                    yield return null;
                    moved |= view.localPosition != rest;
                }
                Assert.IsTrue(moved, "The camera actually shook.");
                float settle = Time.realtimeSinceStartup + 3;
                while (ViewShake.Active && Time.realtimeSinceStartup < settle) yield return null;
                yield return null;
                Assert.AreEqual(rest, view.localPosition, "The view is back at rest after the shake.");

                // A loaded or joined world: the quota may jump (here to 98 %), the elevator stays quiet.
                mining.RestoreFinale(false);
                hud.ObserveQuota(.98);
                Assert.IsFalse(hud.Toasts.Holds(Comment(6, .98)), "A loaded world only reseeds the quota watch.");
                Assert.IsFalse(ViewShake.Active);
                // Afterwards the watch runs normally again from the reseeded value.
                hud.ObserveQuota(.989);
                Assert.IsTrue(hud.Toasts.Holds(Comment(8, .989)));
            }
            finally { ViewShake.Restore(); }
        }

        /// <summary>
        /// A rig that places the camera itself every frame (the vehicle seat's third-person boom) keeps it: the shake sits
        /// on top of the rig's pose, and when the rig puts the camera home (dismount) it stays there after the shake.
        /// </summary>
        [UnityTest]
        public IEnumerator ViewShakeLeavesARigPlacedCameraWhereTheRigPutIt()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var holder = new GameObject("Testrig");
            var camera = new GameObject("Testkamera").AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.SetParent(holder.transform, false);
            var view = camera.transform;
            try
            {
                var home = new Vector3(0, .7f, 0);
                view.localPosition = home;
                ViewShake.Start(camera, view.position, 10, .3f, .4f);
                float maxOffset = 0;
                for (int i = 0; i < 12; i++)
                {
                    var boom = new Vector3(0, 2, -10 - i * .1f);
                    view.localPosition = boom; // the rig, in this frame's Update/LateUpdate before the late shake tick
                    yield return null;
                    maxOffset = Mathf.Max(maxOffset, (view.localPosition - boom).magnitude);
                    Assert.Less((view.localPosition - boom).magnitude, .61f, "The shake sits on the rig's pose of this frame.");
                }
                Assert.Greater(maxOffset, 0, "The shake is visible on top of the rig.");
                view.localPosition = home; // dismount: the rig puts the camera home and stops writing
                float settle = Time.realtimeSinceStartup + 3;
                while (ViewShake.Active && Time.realtimeSinceStartup < settle) yield return null;
                yield return null;
                yield return null;
                Assert.AreEqual(home, view.localPosition, "The end of the shake does not pull the camera back onto the boom.");
            }
            finally
            {
                ViewShake.Restore();
                Object.Destroy(holder);
            }
        }

        private static string Comment(int index, double mined) => Localization.Format("finale.commentLine",
            Localization.Text(Progression.FinaleCommentary.Key(index)), Progression.FinaleCommentary.MissingPercent(mined));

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
