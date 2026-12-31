using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Menus and device windows with the gamepad alone (ENTSCHEIDUNGEN.md #597, #598): every step is a button of a virtual
    /// pad, the code only reads state. After every step something that is on the screen has the focus.
    /// </summary>
    public class GamepadMenuPlayTests
    {
        private const int MaxPresses = 20;
        private static readonly GamepadButton[] Ways =
            { GamepadButton.DpadDown, GamepadButton.DpadUp, GamepadButton.DpadLeft, GamepadButton.DpadRight };

        private Gamepad pad;
        /// <summary>Id of the sorter the device tests work on.</summary>
        private int sorter;
        /// <summary>Puts the player's settings back. In the tear-down: a failing nested coroutine never reaches a finally block.</summary>
        private Action restore;

        [TearDown]
        public void PutBack()
        {
            restore?.Invoke();
            restore = null;
            if (pad != null) InputSystem.RemoveDevice(pad);
            pad = null;
            GameDriver.DisposeCurrent();
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ThePadAloneGoesThroughPauseSettingsAndTheAdvancedPage()
        {
            using var game = new GameDriver();
            pad = InputSystem.AddDevice<Gamepad>();
            yield return game.Load();
            var mining = game.Miner;
            var panel = mining.GetComponent<EarthHud>().Settings;
            KeepSettings(panel);

            yield return Press(GamepadButton.Start);
            Assert.AreEqual(FieldMenu.Pause, mining.Menu, "Start opens the pause menu");
            Assert.AreEqual("Pause:Weiter", Selected().name, "resume has the focus");
            yield return MoveTo("Pause:Einstellungen");
            yield return Press(GamepadButton.South);
            Assert.AreEqual(FieldMenu.Settings, mining.Menu, "A opens the settings");
            Assert.AreEqual("Einstellung:Lautstärke", Selected().name, "the first control has the focus");

            // A slider: left and right are its value.
            float volume = panel.Settings.masterVolume;
            bool louder = volume < .5f;
            yield return Press(louder ? GamepadButton.DpadRight : GamepadButton.DpadLeft);
            if (louder) Assert.Greater(panel.Settings.masterVolume, volume, "right: louder");
            else Assert.Less(panel.Settings.masterVolume, volume, "left: quieter");
            Assert.AreEqual("Einstellung:Lautstärke", Selected().name, "the slider keeps the focus");

            // A list: A opens it, A chooses.
            int wanted = (Mathf.Max(0, Array.IndexOf(FramePacing.Choices, panel.Settings.frameLimit)) + 1) % FramePacing.Choices.Length;
            yield return OpenList("Einstellung:Bildrate");
            yield return MoveTo(CasingDropdown.OptionName + wanted);
            yield return Press(GamepadButton.South);
            Assert.AreEqual(FramePacing.Choices[wanted], panel.Settings.frameLimit, "the chosen frame rate applies");
            Assert.IsFalse(Dropdown("Einstellung:Bildrate").IsOpen, "a choice closes the list");
            Assert.AreEqual("Einstellung:Bildrate", Selected().name, "the row has the focus again");

            // The page of the rare settings, down to its last key.
            yield return MoveTo("Einstellungen:Erweitert");
            yield return Press(GamepadButton.South);
            Assert.IsNotNull(GameDriver.Find("Einstellung:Autospeichern"), "A opens the page");
            Assert.AreEqual("Einstellung:Autospeichern", Selected().name, "the first control of the page has the focus");
            yield return MoveTo("Einstellungen:Shader");

            yield return Press(GamepadButton.East);
            Assert.AreEqual(FieldMenu.Settings, mining.Menu, "B closes the page, not the settings");
            Assert.IsNull(GameDriver.Find("Einstellung:Autospeichern"), "the page is closed");
            Assert.AreEqual("Einstellungen:Erweitert", Selected().name, "the key that opened the page has the focus");
            // Settings return to the title or into the game, never to the pause menu (EarthMining.OpenMenu).
            yield return Press(GamepadButton.East);
            Assert.AreEqual(FieldMenu.Closed, mining.Menu, "B leaves the settings into the game");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ThePadAloneSetsADeviceThroughDropdownAndPickPage()
        {
            using var game = new GameDriver();
            pad = InputSystem.AddDevice<Gamepad>();
            yield return game.Load();
            yield return OpenSorter(game);
            var mining = game.Miner;
            var window = mining.GetComponent<EarthHud>().Building;
            const string row = SorterScreen.MaterialPrefix + "0";
            // What the page offers, in its order: the materials of the program without water.
            var offered = mining.Elevator.Freight.Program.Materials.Select(m => m.Id)
                .Where(m => HarvestInventory.IsResource(m) && m != MaterialId.Water).ToList();
            const int tick = 2;
            Assert.Greater(offered.Count, tick, "enough materials to choose from");
            Assert.AreEqual(SorterMode.Rest, SorterRules.Mode(Config(game), 0), "a new sorter hands everything to outlet A");

            yield return OpenMaterials(window, row);
            yield return MoveTo(CasingPick.RowName + tick);
            Assert.AreEqual(offered[tick].Name(), Selected().GetComponentsInChildren<TMP_Text>().First(t => t.name == "Text").text);
            yield return Press(GamepadButton.South);
            Assert.AreEqual(1, window.Pick.Chosen, "A ticks the row");
            Assert.AreEqual(SorterMode.Rest, SorterRules.Mode(Config(game), 0), "nothing is sent before it is applied");
            yield return MoveTo(CasingPick.ApplyName);
            yield return Press(GamepadButton.South);
            Assert.IsFalse(window.Pick.IsOpen, "applying closes the page");
            Assert.AreEqual(FieldMenu.Building, mining.Menu, "the window stays");
            Selected();
            Assert.AreEqual(SorterMode.Filter, SorterRules.Mode(Config(game), 0));
            Assert.AreEqual(SorterRules.Bit(offered[tick]), SorterRules.Mask(Config(game), 0), $"outlet A names {offered[tick]} alone");

            // B closes what was opened last: the list alone ...
            int[] rules = Config(game);
            yield return OpenList(row);
            yield return Press(GamepadButton.East);
            Assert.IsFalse(Dropdown(row).IsOpen, "B closes the list");
            Assert.AreEqual(FieldMenu.Building, mining.Menu, "and not the window");
            Assert.AreEqual(row, Selected().name, "the row has the focus again");
            // ... the page alone, without what was ticked on it ...
            yield return OpenMaterials(window, row);
            Assert.AreEqual(1, window.Pick.Chosen, "the page knows what is chosen");
            yield return Press(GamepadButton.South);
            Assert.AreEqual(2, window.Pick.Chosen, "another tick");
            yield return Press(GamepadButton.East);
            Assert.IsFalse(window.Pick.IsOpen, "B closes the page");
            Assert.AreEqual(FieldMenu.Building, mining.Menu, "and not the window");
            Selected();
            CollectionAssert.AreEqual(rules, Config(game), "a page that was left changes nothing");
            // ... and then the window.
            yield return Press(GamepadButton.East);
            Assert.AreEqual(FieldMenu.Closed, mining.Menu, "B closes the window");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ThePadReachesEveryControlOfTheMoreMenu()
        {
            using var game = new GameDriver();
            pad = InputSystem.AddDevice<Gamepad>();
            yield return game.Load();
            yield return OpenSorter(game);
            yield return MoveTo(BuildingScreen.MoreButton);
            yield return Press(GamepadButton.South);
            Assert.IsNotNull(GameDriver.Find(BuildingScreen.HelpButton), "A opens the menu");
            Assert.AreEqual(BuildingScreen.MoveButton, Selected().name, "its first entry has the focus");
            yield return MoveTo(BuildingScreen.HelpButton);
            yield return MoveTo(BuildingScreen.DemolishButton);
            yield return MoveTo(BuildingScreen.MoveButton);

            yield return Press(GamepadButton.East);
            Assert.IsNull(GameDriver.Find(BuildingScreen.HelpButton), "B closes the menu");
            Assert.AreEqual(FieldMenu.Building, game.Miner.Menu, "the window stays open");
            Assert.AreEqual(BuildingScreen.MoreButton, Selected().name, "the three dots have the focus again");
            Assert.IsNotNull(game.Miner.Buildings.Ledger.Find(sorter), "walking the entries does nothing");
            yield return Press(GamepadButton.East);
            Assert.AreEqual(FieldMenu.Closed, game.Miner.Menu, "B closes the window");
        }

        // ------------------------------------------------------------------ the pad

        /// <summary>Taps a button: two frames down, two frames up. Frames, not seconds: the pause menu stops the clock.</summary>
        private IEnumerator Press(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;
        }

        /// <summary>What the pad stands on: always there, on the screen and, where the control has one, inside its cyan frame.</summary>
        private static GameObject Selected()
        {
            var at = EventSystem.current.currentSelectedGameObject;
            Assert.IsTrue(at != null, "the focus is lost");
            Assert.IsTrue(at.activeInHierarchy, $"the focus is on '{at.name}', which is not on the screen");
            var focus = at.GetComponent<CasingFocus>();
            if (focus) Assert.IsTrue(focus.Frame.enabled, $"'{at.name}' shows that it has the focus");
            return at;
        }

        /// <summary>
        /// Moves the focus to an object with the d-pad. The order of the controls follows from where they stand, so the way
        /// is not written down: before every press the navigation of the UI is asked for the shortest one.
        /// </summary>
        private IEnumerator MoveTo(string name)
        {
            var target = GameDriver.Require(name);
            var visited = new List<string>();
            while (true)
            {
                var at = Selected();
                visited.Add(at.name);
                if (at == target) yield break;
                string way = string.Join(" > ", visited);
                Assert.LessOrEqual(visited.Count, MaxPresses, $"'{name}' is not reached: {way}");
                var next = FirstStep(at.GetComponent<Selectable>(), target, out string reachable);
                Assert.IsTrue(next.HasValue, $"the d-pad never leads to '{name}'. Visited: {way}. Within reach: {reachable}");
                yield return Press(next.Value);
            }
        }

        /// <summary>First press of the shortest way, or null when no way leads there.</summary>
        private static GamepadButton? FirstStep(Selectable from, GameObject target, out string reachable)
        {
            var first = new Dictionary<Selectable, GamepadButton>();
            var seen = new HashSet<Selectable> { from };
            var open = new Queue<Selectable>();
            open.Enqueue(from);
            reachable = null;
            while (open.Count > 0)
            {
                var at = open.Dequeue();
                foreach (var way in Ways)
                {
                    var next = Neighbour(at, way);
                    if (!next || !next.IsActive() || !seen.Add(next)) continue;
                    first[next] = at == from ? way : first[at];
                    if (next.gameObject == target) return first[next];
                    open.Enqueue(next);
                }
            }
            reachable = string.Join(", ", seen.Select(s => s.name));
            return null;
        }

        /// <summary>Where a press leads (a slider keeps left and right for its value, a text field every direction while it is edited).</summary>
        private static Selectable Neighbour(Selectable at, GamepadButton way, bool throughFields = false)
        {
            if (at is TMP_InputField && !throughFields) return null;
            // Only the control with the focus knows its neighbours (CasingNavigator); the others are asked here.
            CasingNavigator.Wire(at);
            switch (way)
            {
                case GamepadButton.DpadDown: return at.FindSelectableOnDown();
                case GamepadButton.DpadUp: return at.FindSelectableOnUp();
                case GamepadButton.DpadLeft: return at.FindSelectableOnLeft();
                default: return at.FindSelectableOnRight();
            }
        }

        /// <summary>
        /// Adds to <paramref name="failures"/> every usable control under <paramref name="root"/> that the d-pad never leads
        /// to from where the focus stands (ENTSCHEIDUNGEN.md #602), and a screen on which nothing has the focus.
        /// </summary>
        internal static void Unreached(RectTransform root, string state, List<string> failures)
        {
            var events = EventSystem.current;
            var at = events ? events.currentSelectedGameObject : null;
            var from = at && at.activeInHierarchy ? at.GetComponent<Selectable>() : null;
            if (!from)
            {
                failures.Add($"{state}: nothing has the focus");
                return;
            }
            var seen = new HashSet<Selectable> { from };
            var open = new Queue<Selectable>();
            open.Enqueue(from);
            while (open.Count > 0)
            {
                var here = open.Dequeue();
                foreach (var way in Ways)
                {
                    // A text field is no dead end here: A or B ends the editing, then the d-pad moves on.
                    var next = Neighbour(here, way, true);
                    if (next && next.IsActive() && next.IsInteractable() && seen.Add(next)) open.Enqueue(next);
                }
            }
            var missed = new List<string>();
            foreach (var control in root.GetComponentsInChildren<Selectable>())
            {
                if (seen.Contains(control) || !control.IsInteractable() || control.navigation.mode == Navigation.Mode.None) continue;
                bool shown = true;
                foreach (var group in control.GetComponentsInParent<CanvasGroup>()) shown &= group.alpha >= .05f;
                if (shown) missed.Add(control.transform.parent.name + "/" + control.name);
            }
            if (missed.Count > 0) failures.Add($"{state}: from '{from.name}' the d-pad never reaches {string.Join(", ", missed)}");
        }

        // ------------------------------------------------------------------ menus and devices

        private static CasingDropdown Dropdown(string row) => GameDriver.Require(row).GetComponent<CasingDropdown>();

        private IEnumerator OpenList(string row)
        {
            yield return MoveTo(row);
            yield return Press(GamepadButton.South);
            Assert.IsTrue(Dropdown(row).IsOpen, $"A opens the list of '{row}'");
            StringAssert.StartsWith(CasingDropdown.OptionName, Selected().name, "an option has the focus");
        }

        /// <summary>From the row of an outlet through its list to the page with the materials.</summary>
        private IEnumerator OpenMaterials(BuildingScreen window, string row)
        {
            yield return OpenList(row);
            yield return MoveTo(CasingDropdown.OptionName + SorterScreen.MaterialsOption);
            yield return Press(GamepadButton.South);
            Assert.IsTrue(window.Pick.IsOpen, "the entry opens the page with the materials");
            Assert.AreEqual(CasingPick.RowName + 0, Selected().name, "its first row has the focus");
        }

        private int[] Config(GameDriver game) => (int[])SorterRules.OrDefault(game.Miner.Buildings.Ledger.Find(sorter).Config).Clone();

        /// <summary>Builds a sorter beside the player and opens its window like a player: look at it, press Y.</summary>
        private IEnumerator OpenSorter(GameDriver game)
        {
            var miner = game.Miner;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"));
            Assert.IsTrue(developer.SetCredits(1000000));
            yield return null;
            yield return PumpDriver.PlaceNear(game, BuildingKind.Sorter, game.Player.transform.position, 10, 35);
            sorter = PumpDriver.Built;
            Assert.Greater(sorter, 0, PumpDriver.Refused);
            var root = miner.Buildings.RootOf(sorter);
            Vector3 up = root.up;
            miner.Planet.EnsureLoadedAround(root.position, 24);
            // As PumpDriver.Use, which works with the keyboard: a tree in the way sends the player round the building.
            foreach (var side in new[] { root.forward, root.right, -root.right, -root.forward })
            {
                Vector3 eye = root.position + side * 2.6f + up * 1.2f;
                miner.Place(Station.CrewLocation.Planet, eye, Quaternion.LookRotation(Vector3.ProjectOnPlane(root.position - eye, up).normalized, up));
                foreach (float pitch in new[] { 8f, 20f, 0f, 32f })
                {
                    game.Look(pitch);
                    yield return new WaitForSeconds(.4f);
                    if (miner.Buildings.Aimed == sorter) break;
                }
                if (miner.Buildings.Aimed == sorter) break;
            }
            Assert.AreEqual(sorter, miner.Buildings.Aimed, "the sorter is under the crosshair");
            yield return Press(GamepadButton.North);
            Assert.AreEqual(FieldMenu.Building, miner.Menu, $"Y opens the window: {miner.BuildMessage}");
            Assert.AreEqual(sorter, miner.Device.Id, "of the sorter");
            Selected();
        }

        /// <summary>The panel writes settings.json; in the interactive editor that is the player's real file.</summary>
        private void KeepSettings(SettingsPanel panel)
        {
            string path = panel.SettingsPath, stored = JsonUtility.ToJson(panel.Settings);
            byte[] file = File.Exists(path) ? File.ReadAllBytes(path) : null;
            restore = () =>
            {
                if (panel)
                {
                    JsonUtility.FromJsonOverwrite(stored, panel.Settings);
                    panel.Apply(false);
                }
                if (file != null) File.WriteAllBytes(path, file);
                else File.Delete(path);
            };
        }
    }
}
