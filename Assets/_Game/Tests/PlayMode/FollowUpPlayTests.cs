using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>PLN-01, MIN-03/04, TLS-03, BLD-12/13, WRK-02, NET-03: follow-up cases on the loaded game.</summary>
    public class FollowUpPlayTests
    {
        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        [UnityTest]
        public IEnumerator Pln01_TheLoadedCampaignPlanetHasAtLeastOneKilometreCircumference()
        {
            using var game = new GameDriver();
            yield return game.Load();
            float circumference = 2 * Mathf.PI * game.Miner.Planet.Earth.Radius;
            Debug.Log($"[QA] radius {game.Miner.Planet.Earth.Radius} m, circumference {circumference:F1} m");
            Assert.GreaterOrEqual(circumference, 1000f);
        }

        private static IEnumerator ApproachMinigame(GameDriver game, string name)
        {
            game.Miner.Place(Station.CrewLocation.Station, game.Miner.Hub.Pad.transform.position + game.Miner.Hub.Pad.transform.up * 1.2f,
                game.Miner.Hub.Pad.transform.rotation);
            yield return new WaitForSeconds(.5f);
            var machine = GameDriver.Require(name).transform;
            Vector3 up = game.Player.Gravity.Up(machine.position);
            Vector3 stand = machine.position + machine.forward * 1.8f + up * 1.2f;
            game.Miner.Place(Station.CrewLocation.Station, stand,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(machine.position - stand, up).normalized, up));
            yield return new WaitForSeconds(.5f);
        }

        /// <summary>
        /// Plays a full round with the keys the game itself asks for: whenever the text "Auftrag" shows a key in
        /// brackets ([A], [D], [W], [Space]) the test presses it.
        /// </summary>
        [UnityTest]
        public IEnumerator Min03_BothMinigamesPlayAFullRoundScoreAbortRestartAndReturn(
            [Values("Minispiel:Schrottball", "Minispiel:Frachtsortierer")] string name)
        {
            using var game = new GameDriver();
            yield return game.Load();
            long credits = game.Miner.Elevator.Freight.Credits;
            long carried = game.Miner.Inventory.Amount;
            yield return ApproachMinigame(game, name);
            yield return game.Press(Key.E);
            var panel = GameDriver.Require("Minispiel.Panel");
            Assert.AreEqual(0, GameDriver.NumberIn(GameDriver.TextOf(panel, "Punkte")));
            // Abort and restart.
            yield return game.Press(Key.Escape);
            Assert.IsNull(GameDriver.Find("Minispiel.Panel"), "Esc aborts");
            yield return new WaitForSeconds(.3f);
            yield return game.Press(Key.E);
            panel = GameDriver.Require("Minispiel.Panel");
            float end = Time.realtimeSinceStartup + 120;
            long best = 0;
            var keys = new Dictionary<string, Key> { { "[A]", Key.A }, { "[D]", Key.D }, { "[W]", Key.W }, { "[Space]", Key.Space } };
            while (Time.realtimeSinceStartup < end && !GameDriver.TextOf(panel, "Ergebnis").Any(char.IsDigit))
            {
                string order = GameDriver.TextOf(panel, "Auftrag");
                var match = keys.FirstOrDefault(k => order.Contains(k.Key));
                if (match.Key != null) yield return game.Press(match.Value);
                else yield return null;
                best = Math.Max(best, GameDriver.NumberIn(GameDriver.TextOf(panel, "Punkte")));
            }
            Assert.Greater(best, 0, "scores through the shown inputs");
            Assert.IsTrue(GameDriver.TextOf(panel, "Ergebnis").Any(char.IsDigit), "the round ends with a result");
            yield return game.Press(Key.E);
            Assert.AreEqual(0, GameDriver.NumberIn(GameDriver.TextOf(GameDriver.Require("Minispiel.Panel"), "Punkte")), "new round");
            yield return game.Press(Key.Escape);
            Assert.AreEqual(credits, game.Miner.Elevator.Freight.Credits, "optional fun: the economy is untouched");
            Assert.AreEqual(carried, game.Miner.Inventory.Amount);
            Vector3 start = game.Player.transform.position;
            yield return game.HoldFor(.8f, Key.S);
            Assert.Greater(Vector3.Distance(start, game.Player.transform.position), .5f, "the expedition continues");
        }

        [UnityTest]
        public IEnumerator Tls03_TheToolLadderGoesFromScratchingToHugeCuts()
        {
            using var game = new GameDriver();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return game.Load();
                Assert.GreaterOrEqual(MiningTools.Count, 10, "deutlich größerer Werkzeugkatalog");
                var developer = game.Miner.GetComponent<DeveloperMode>();
                var planet = game.Miner.Planet;
                game.Miner.Inventory.Resize(50000 * GameDriver.Unit);
                var rates = new List<float>();
                var shapes = new HashSet<string>();
                for (int i = 0; i < MiningTools.Count; i++)
                {
                    developer.SetToolOwned((MiningTool)i, true);
                    Assert.IsTrue(game.Miner.EquipTool((MiningTool)i), ((MiningTool)i).ToString());
                    // A fresh spot on the landing meadow for every tool.
                    Vector3 n = Quaternion.AngleAxis(i * 31, planet.Earth.SpawnDirection) *
                        (Quaternion.AngleAxis(12, Vector3.right) * planet.Earth.SpawnDirection);
                    Vector3 up = planet.transform.TransformDirection(n);
                    game.Miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(n * (planet.Earth.SurfaceRadius(n) + 1.2f)),
                        Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
                    yield return new WaitForSeconds(.5f);
                    game.Look(70);
                    yield return null;
                    var before = new HashSet<Vector3Int>(planet.Data.Removed);
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                    yield return new WaitForSeconds(3);
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return null;
                    var cut = planet.Data.Removed.Where(c => !before.Contains(c)).ToList();
                    rates.Add(cut.Count * 20f);
                    if (cut.Count > 0)
                    {
                        var min = cut.Aggregate(cut[0], Vector3Int.Min);
                        var max = cut.Aggregate(cut[0], Vector3Int.Max);
                        var size = max - min + Vector3Int.one;
                        shapes.Add($"{size.x}x{size.y}x{size.z}");
                    }
                    Debug.Log($"[QA] tool {(MiningTool)i}: {cut.Count} m3 in 3 s");
                }
                Assert.Greater(rates[0], 0, "the starter drill mines");
                Assert.Greater(rates.Max(), rates[0] * 25, "the endgame tool is a different class");
                Assert.GreaterOrEqual(shapes.Count, 6, "different cut shapes");
                var chunk = planet.Data.CellsPerChunk;
                Assert.Greater(rates.Max() / 20f, chunk * chunk, "one endgame working step spans several chunks");
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest]
        public IEnumerator Bld12_TheGamepadSelectsAndCancelsABuildingWithoutCost()
        {
            using var game = new GameDriver();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return game.Load();
                Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().ApplyPreset("mid"));
                long credits = game.Miner.Elevator.Freight.Credits;
                yield return null;
                IEnumerator Tap(GamepadButton button)
                {
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return null;
                    yield return null;
                }
                // D-pad up (Player/OpenBuildPanel) opens the build plan on foot without any tool switch (#174).
                yield return Tap(GamepadButton.DpadUp);
                GameDriver.Require("Baupanel");
                var focus = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
                Assert.IsNotNull(focus, "pad focus");
                StringAssert.StartsWith("BuildEntry:", focus.name, "the pad focus sits on a card");
                // RB / LB switch the category; coming back restores the card that was selected there (plan §2).
                var panel = GameDriver.BuildPanel;
                int category = panel.ActiveCategory;
                string chosen = panel.SelectedId;
                yield return Tap(GamepadButton.RightShoulder);
                Assert.AreEqual((category + 1) % UI.BuildPanel.Categories, panel.ActiveCategory, "RB: next category");
                yield return Tap(GamepadButton.LeftShoulder);
                Assert.AreEqual(category, panel.ActiveCategory, "LB: back");
                Assert.AreEqual(chosen, panel.SelectedId, "the card of the category is remembered");
                Assert.AreEqual("BuildEntry:" + chosen,
                    UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.name, "focus follows");
                Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active, "browsing starts nothing");
                // A places the focused card.
                yield return Tap(GamepadButton.South);
                Assert.IsNull(GameDriver.Find("Baupanel"));
                Assert.AreNotEqual(BuildChoice.None, game.Miner.Planner.Active);
                yield return Tap(GamepadButton.East);
                Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active);
                Assert.AreEqual(credits, game.Miner.Elevator.Freight.Credits);
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest]
        public IEnumerator Bld13_ABlockedSiteNeverCharges()
        {
            using var game = new GameDriver();
            yield return game.Load();
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().ApplyPreset("mid"));
            long credits = game.Miner.Elevator.Freight.Credits;
            // The build plan no longer starts a preview by itself (#174); B still starts the mast tool.
            yield return game.Press(Key.B);
            // Planner: B takes the mast tool, never a funnel.
            Assert.AreEqual(BuildChoice.Beam, game.Miner.Planner.Active, "B starts the mast tool");
            Assert.AreEqual(Logistics.BeamPart.Mast, game.Miner.Planner.Part);
            // Aim into the sky: no ground.
            game.Look(-80);
            yield return null;
            game.Miner.Planner.Refresh();
            yield return game.Press(Key.E);
            Assert.AreEqual(credits, game.Miner.Elevator.Freight.Credits);
            Assert.IsFalse(game.Miner.Beams.HasHopper);
            Assert.AreEqual(0, game.Miner.Beams.Lines.Count, "nothing was built");
        }

        /// <summary>Three Windows players of the same build join the editor host (build the player first).</summary>
        [UnityTest]
        public IEnumerator Net03_AHostAcceptsThreeGuests()
        {
            string exe = Path.GetFullPath("Builds/Prototyp/PlanetHarvest.exe");
            if (!File.Exists(exe)) Assert.Ignore("Erfordert den Windows-Build unter Builds/Prototyp.");
            using var game = new GameDriver();
            yield return game.Load();
            var count = typeof(ExpeditionCrew).GetProperty("GuestCount");
            Assert.IsNotNull(count, "ExpeditionCrew.GuestCount fehlt (Host nimmt nur einen Gast an)");
            // Own port: the game's crew port may be held by a running editor session.
            const int port = 24798;
            game.Miner.Crew.Host(port);
            var guests = new List<Process>();
            try
            {
                for (int i = 0; i < 3; i++)
                    guests.Add(Process.Start(new ProcessStartInfo(exe,
                        $"-batchmode -nographics -harvestJoin 127.0.0.1 -harvestPort {port} -logFile \"{Path.GetFullPath($"Logs/coop-gast{i}.log")}\"")
                    { UseShellExecute = false, CreateNoWindow = true }));
                float limit = Time.realtimeSinceStartup + 90;
                while ((int)count.GetValue(game.Miner.Crew) < 3 && Time.realtimeSinceStartup < limit) yield return null;
                Assert.AreEqual(3, (int)count.GetValue(game.Miner.Crew));
            }
            finally
            {
                game.Miner.Crew.StopSession();
                foreach (var guest in guests) if (!guest.HasExited) { guest.Kill(); guest.WaitForExit(5000); }
            }
        }
    }
}
