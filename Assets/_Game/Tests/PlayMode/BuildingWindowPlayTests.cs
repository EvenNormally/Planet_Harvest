using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The one window of every building, chain part and robot (ENTSCHEIDUNGEN.md #246): it opens for each of them, always
    /// says what is going on, offers its tabs and fixed actions, and no text is cut in either language. Pictures of every
    /// window go to the evidence folder.
    /// </summary>
    public class BuildingWindowPlayTests
    {
        private static readonly BuildingKind[] Kinds =
        {
            BuildingKind.Workshop, BuildingKind.Survey, BuildingKind.Buffer, BuildingKind.Teleporter, BuildingKind.Depot, BuildingKind.PumpHub,
            BuildingKind.BallTank, BuildingKind.Sorter, BuildingKind.Merger, BuildingKind.DroneSender, BuildingKind.DroneReceiver, BuildingKind.Hangar,
            BuildingKind.Silo, BuildingKind.GreatStore, BuildingKind.CargoDock, BuildingKind.CollectorStation
        };

        private static void CheckTexts(EarthHud hud, string state, List<string> problems)
        {
            Canvas.ForceUpdateCanvases();
            var window = hud.CanvasRoot.Find(BuildingScreen.ObjectName);
            foreach (var label in window.GetComponentsInChildren<TMP_Text>())
            {
                if (string.IsNullOrWhiteSpace(label.text)) continue;
                label.ForceMeshUpdate();
                if (label.isTextOverflowing || label.isTextTruncated)
                    problems.Add($"{state}: {label.transform.parent.name}/{label.name} \"{label.text}\" is cut");
                if (label.text.Contains("{0") || System.Text.RegularExpressions.Regex.IsMatch(label.text, @"^[a-z]+(\.[A-Za-z0-9]+)+$"))
                    problems.Add($"{state}: {label.name} shows \"{label.text}\"");
            }
        }

        internal static IEnumerator LookAt(GameDriver game, DeviceTarget target, string name, List<string> problems)
        {
            var miner = game.Miner;
            var hud = miner.GetComponent<EarthHud>();
            Assert.IsTrue(miner.OpenDevice(target), $"{name}: the window opens");
            foreach (var language in new[] { GameLanguage.English, GameLanguage.German })
            {
                Localization.Language = language;
                yield return null;
                hud.Building.Redraw();
                yield return null;
                GameDriver.Require(BuildingScreen.ObjectName);
                Assert.IsNotEmpty(hud.Building.StatusText, name + " says what it does");
                foreach (string button in new[] { BuildingScreen.SwitchButton, BuildingScreen.MoveButton, BuildingScreen.DemolishButton, BuildingScreen.CloseButton })
                    Assert.IsNotNull(GameDriver.Find(button), $"{name}: {button}");
                foreach (BuildingScreen.Tab tab in System.Enum.GetValues(typeof(BuildingScreen.Tab)))
                {
                    if (GameDriver.Find(BuildingScreen.TabPrefix + tab) == null) continue;
                    hud.Building.ShowTab(tab);
                    Assert.AreEqual(tab, hud.Building.Current);
                    yield return null;
                    CheckTexts(hud, $"{language} {name} {tab}", problems);
                    if (language == GameLanguage.German) yield return GameDriver.Evidence($"fenster_{name}_{tab}", .1f);
                    var ports = tab == BuildingScreen.Tab.Special ? GameDriver.Find(StoragePart.PagePrefix + 1) : null;
                    if (ports != null)
                    {
                        // The storage rules have a second page: outlets and inlets.
                        ports.GetComponent<Button>().onClick.Invoke();
                        yield return null;
                        CheckTexts(hud, $"{language} {name} ports", problems);
                        if (language == GameLanguage.German) yield return GameDriver.Evidence($"fenster_{name}_Anschluesse", .1f);
                        GameDriver.Find(StoragePart.PagePrefix + 0).GetComponent<Button>().onClick.Invoke();
                        yield return null;
                    }
                    if (tab != BuildingScreen.Tab.Links) continue;
                    foreach (string add in new[] { LinksPanel.AddIn, LinksPanel.AddOut })
                    {
                        var button = GameDriver.Find(add);
                        if (button == null) continue;
                        button.GetComponent<Button>().onClick.Invoke();
                        yield return null;
                        CheckTexts(hud, $"{language} {name} {add}", problems);
                        if (language == GameLanguage.German) yield return GameDriver.Evidence($"fenster_{name}_{(add == LinksPanel.AddIn ? "Quellen" : "Ziele")}", .1f);
                        hud.Building.ShowTab(BuildingScreen.Tab.Links);
                        hud.Building.Links.Choose(false, false);
                        yield return null;
                    }
                }
            }
            miner.CloseMenu();
            yield return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryDeviceOpensTheSameCompleteWindow()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"));
            Assert.IsTrue(developer.SetCredits(1000000));
            yield return null;
            var previous = Localization.Language;
            var problems = new List<string>();
            try
            {
                Vector3 home = game.Player.transform.position;
                float ring = 10;
                var ids = new Dictionary<BuildingKind, int>();
                foreach (var kind in Kinds)
                {
                    yield return PumpDriver.PlaceNear(game, kind, home, ring, ring + 25);
                    Assert.Greater(PumpDriver.Built, 0, $"{kind}: {PumpDriver.Refused}");
                    ids[kind] = PumpDriver.Built;
                }
                var program = miner.Elevator.Freight.Program;
                miner.Inventory.Resize(500 * GameDriver.Unit);
                foreach (var spec in program.Materials)
                    if (spec.Id != MaterialId.Water) miner.Buildings.Ledger.Find(ids[BuildingKind.Buffer]).Content.TryAdd(spec.Id, 12 * GameDriver.Unit);
                foreach (var kind in Kinds)
                    yield return LookAt(game, DeviceTarget.Building(ids[kind]), kind.ToString(), problems);

                // A hopper with a mast, next to the store: the store's connections name it.
                var beams = miner.Beams;
                var store = beams.Sources.First(x => x.SourceId == ids[BuildingKind.Buffer]);
                Vector3 outlet = store.OutletPosition;
                Vector3 up = (outlet - miner.Planet.transform.position).normalized;
                string refused = null;
                for (int i = 0; i < 16 && beams.Lines.All(l => l.NodeCount < 2); i++)
                {
                    Vector3 side = Quaternion.AngleAxis(i * 45, up) * Vector3.ProjectOnPlane(miner.Planet.transform.forward, up).normalized;
                    // The hopper beside the store, the mast eight metres from the hopper.
                    Vector3 from = beams.Lines.Any(l => l.NodeCount == 1) ? beams.LastFoot + side * 8 : outlet + side * (4 + i / 8 * 3);
                    if (!miner.Placement.Surface(miner.Planet.transform.InverseTransformPoint(from).normalized, out var ground, out var normal)) continue;
                    beams.TryBuild(ground, miner.Elevator.Freight, out refused, 0, normal);
                    yield return null;
                }
                var line = beams.Lines.FirstOrDefault(l => l.NodeCount > 1);
                Assert.IsNotNull(line, $"a chain beside the store: {refused}");
                yield return LookAt(game, DeviceTarget.Of(line, 0), "Trichter", problems);
                yield return LookAt(game, DeviceTarget.Of(line, 1), "Mast", problems);
                yield return LookAt(game, DeviceTarget.Building(ids[BuildingKind.Buffer]), "Buffer_verbunden", problems);

                yield return PumpDriver.Place(game, BuildingKind.ShorePump, 0);
                Assert.Greater(PumpDriver.Built, 0, $"shore pump: {PumpDriver.Refused}");
                yield return LookAt(game, DeviceTarget.Building(PumpDriver.Built), "ShorePump", problems);
            }
            finally { Localization.Language = previous; }
            Assert.IsEmpty(problems, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(60)));
        }

        [UnityTest]
        public IEnumerator DismantlingInTheWindowAsksFirstAndRefunds()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("mid"));
            Assert.IsTrue(developer.SetCredits(100000));
            yield return PumpDriver.PlaceNear(game, BuildingKind.Buffer, game.Player.transform.position, 8, 20);
            int id = PumpDriver.Built;
            Assert.Greater(id, 0, PumpDriver.Refused);
            var root = miner.Buildings.RootOf(id);
            miner.Place(Station.CrewLocation.Planet, root.position + root.forward * 4 + root.up * 1.2f, Quaternion.LookRotation(-root.forward, root.up));
            yield return new WaitForSeconds(.4f);
            var target = DeviceTarget.Building(id);
            Assert.IsTrue(miner.OpenDevice(target));
            yield return null;
            Assert.IsTrue(miner.AtDevice(target), "close enough to act");
            long credits = miner.Elevator.Freight.Credits;

            GameDriver.Click(BuildingScreen.SwitchButton);
            yield return null;
            Assert.IsTrue(miner.Buildings.Ledger.Find(id).SwitchedOff, "switched off");
            Assert.AreEqual(SheetFix.SwitchOn, miner.GetComponent<EarthHud>().Building.State.Fix, "the window offers the way back");
            GameDriver.Click(BuildingScreen.FixButton);
            yield return null;
            Assert.IsFalse(miner.Buildings.Ledger.Find(id).SwitchedOff, "the button beside the sentence fixed it");

            GameDriver.Click(BuildingScreen.DemolishButton);
            yield return null;
            Assert.IsNotNull(miner.Buildings.Ledger.Find(id), "the first click only asks");
            Assert.AreEqual(credits, miner.Elevator.Freight.Credits);
            GameDriver.Click(BuildingScreen.DemolishButton);
            yield return null;
            yield return null;
            Assert.IsNull(miner.Buildings.Ledger.Find(id), "the second click dismantles");
            Assert.Greater(miner.Elevator.Freight.Credits, credits, "refunded");
            Assert.AreEqual(FieldMenu.Closed, miner.Menu, "the window of a vanished building closes");
        }
    }
}
