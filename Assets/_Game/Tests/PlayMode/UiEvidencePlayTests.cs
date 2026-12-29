using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Opens the HUD and every main menu once in a mid-game state. While <see cref="GameDriver.EvidenceFlag"/> exists each
    /// one is pictured for the UI report (Docs/Reports/UI); without it the test only proves that the screens open.
    /// </summary>
    public class UiEvidencePlayTests
    {
        private static readonly (FieldMenu menu, string name)[] Screens =
        {
            (FieldMenu.Inventory, "inventar"), (FieldMenu.Build, "bauplan"), (FieldMenu.Shipping, "versand"),
            (FieldMenu.Skills, "skilltree"), (FieldMenu.Logistics, "logistik"), (FieldMenu.Workshop, "bank"),
            (FieldMenu.Teleport, "teleporter"), (FieldMenu.Pause, "pause"), (FieldMenu.Settings, "einstellungen"),
            (FieldMenu.Tutorial, "anleitung")
        };

        [TearDown]
        public void Clean() => GameDriver.DisposeCurrent();

        [UnityTest, Timeout(300000)]
        public IEnumerator TheHudAndEveryMenuOpenAndArePictured()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var previous = Localization.Language;
            try
            {
                Localization.Language = GameLanguage.German;
                Assert.IsTrue(miner.GetComponent<DeveloperMode>().ApplyPreset("mid"), "mid-game preset");
                int given = 0;
                foreach (var spec in miner.Elevator.Freight.Program.Materials)
                    if (given < 5 && miner.Inventory.TryAdd(spec.Id, (2 + given) * GameDriver.Unit)) given++;
                yield return new WaitForSeconds(1.5f);
                Assert.AreEqual(FieldMenu.Closed, miner.Menu);
                yield return GameDriver.Evidence("hud_ruhe");
                var hud = miner.GetComponent<EarthHud>();
                // F1 unfolds every key that works now; again folds it.
                int compact = hud.Actions.Count;
                Assert.Greater(compact, 1, "the key list says what can be done");
                Assert.LessOrEqual(compact, ActionGuide.CompactRows);
                yield return game.Press(UnityEngine.InputSystem.Key.F1);
                yield return new WaitForSeconds(.3f);
                Assert.IsTrue(hud.Actions.Expanded, "F1 unfolds the key list");
                Assert.Greater(hud.Actions.Count, compact, "unfolded it lists more");
                yield return GameDriver.Evidence("hud_alle_tasten");
                yield return game.Press(UnityEngine.InputSystem.Key.F1);
                yield return new WaitForSeconds(.3f);
                Assert.IsFalse(hud.Actions.Expanded);
                foreach (var (menu, name) in Screens)
                {
                    miner.OpenMenu(menu);
                    yield return null;
                    yield return null;
                    Assert.AreEqual(menu, miner.Menu, name + " opens");
                    yield return GameDriver.Evidence(name);
                    // Sub menus return to their parent first.
                    for (int i = 0; i < 3 && miner.Menu != FieldMenu.Closed; i++) miner.CloseMenu();
                    yield return null;
                    Assert.AreEqual(FieldMenu.Closed, miner.Menu, name + " closes");
                }
                // Signs in the world (container, port, hopper filter): each kind once, seen from the front.
                if (GameDriver.EvidenceOn)
                {
                    var seen = new System.Collections.Generic.HashSet<string>();
                    foreach (var label in Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsSortMode.None))
                    {
                        if (seen.Count >= 4 || string.IsNullOrEmpty(label.text) || !label.transform.Find("Tafel")) continue;
                        if (!seen.Add(label.name)) continue;
                        Vector3 at = label.transform.position;
                        yield return game.EvidenceFrom("schild_" + seen.Count + "_" + label.name, at - label.transform.forward * 3.2f, at);
                    }
                }
            }
            finally { Localization.Language = previous; }
        }

        /// <summary>
        /// Measures what the UI costs (Docs/Reports/QA-023): main thread time and managed allocation per frame with the HUD
        /// off, with the HUD, with the inventory and with a device window open. The numbers go to the log; the test only
        /// fails when the HUD at rest allocates every frame, which the project rules forbid.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheUiCostIsMeasured()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var hud = miner.GetComponent<EarthHud>();
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().ApplyPreset("mid"), "mid-game preset");
            yield return new WaitForSeconds(OreList.Seconds + 2);
            var canvas = hud.CanvasRoot.GetComponent<Canvas>();
            var results = new System.Text.StringBuilder("UI cost (ms main thread / bytes allocated per frame, median of 240 frames):");

            canvas.enabled = false;
            hud.enabled = false;
            yield return Measure("HUD off", results);
            long offBytes = lastBytes;
            canvas.enabled = true;
            hud.enabled = true;
            yield return new WaitForSeconds(.5f);
            yield return Measure("HUD", results);
            long hudBytes = lastBytes;

            miner.OpenMenu(FieldMenu.Inventory);
            yield return new WaitForSeconds(.5f);
            yield return Measure("Inventory", results);
            miner.CloseMenu();
            yield return null;

            yield return PumpDriver.PlaceNear(game, Buildings.BuildingKind.Buffer, game.Player.transform.position, 10, 35);
            if (PumpDriver.Built > 0)
            {
                miner.OpenDevice(DeviceTarget.Building(PumpDriver.Built));
                yield return new WaitForSeconds(.5f);
                Assert.AreEqual(FieldMenu.Building, miner.Menu);
                yield return Measure("Device window", results);
                miner.CloseMenu();
            }
            Debug.Log(results.ToString());
            Assert.LessOrEqual(hudBytes - offBytes, 64, "the HUD at rest allocates nothing per frame");
        }

        private static long lastBytes;

        private static IEnumerator Measure(string name, System.Text.StringBuilder into)
        {
            const int frames = 240;
            var times = new float[frames];
            var bytes = new long[frames];
            using var time = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "Main Thread");
            using var allocated = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            yield return null;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                times[i] = time.LastValue / 1e6f;
                bytes[i] = allocated.LastValue;
            }
            System.Array.Sort(times);
            System.Array.Sort(bytes);
            lastBytes = bytes[frames / 2];
            into.Append($"\n  {name}: {times[frames / 2]:F2} ms (p95 {times[frames * 95 / 100]:F2}) / {bytes[frames / 2]} B (p95 {bytes[frames * 95 / 100]})");
        }
    }
}
