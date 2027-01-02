using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>PNL-*, GEB-*, WRK-*, TRK-*: build panel, buildings and their functions through the normal controls.</summary>
    public class BuildPanelPlayTests
    {
        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        private static readonly string[] Ids =
            { "hopper", "mast", "robot", "pump", "teleporter", "elevatorBase", "workshop", "sorter", "buffer", "pumphub", "survey" };

        /// <summary>V opens the build plan anywhere on foot on the planet, whatever is in hand (ENTSCHEIDUNGEN.md #174).</summary>
        private static IEnumerator OpenPanel(GameDriver game)
        {
            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
        }

        /// <summary>Developer preset "mid" unlocks the blueprints and pays; used where the test is not about unlocking.</summary>
        private static IEnumerator Rich(GameDriver game)
        {
            var developer = game.Miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("mid"));
            Assert.IsTrue(developer.SetCredits(100000));
            yield return null;
        }

        /// <summary>
        /// Looks around at the ground until the preview is valid, then confirms with the interact key. Fails if the
        /// building never gets a valid preview near the landing meadow.
        /// </summary>
        private static IEnumerator AimAndBuild(GameDriver game)
        {
            var planet = game.Miner.Planet.transform;
            Vector3 home = planet.InverseTransformPoint(game.Player.transform.position).normalized;
                for (int i = 0; i < 40; i++)
            {
                Vector3 side = Quaternion.AngleAxis(i * 77, home) * Vector3.Cross(home, Vector3.right).normalized;
                Vector3 n = (home * 150 + side * (4 + i)).normalized;
                Vector3 up = planet.TransformDirection(n);
                float ground = game.Miner.Planet.Earth.SurfaceRadius(n);
                game.Miner.Place(Station.CrewLocation.Planet, planet.TransformPoint(n * (ground + 1.2f)),
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.forward, up).normalized, up));
                yield return new WaitForSeconds(.2f);
                game.Look(35);
                yield return null;
                game.Miner.Planner.Refresh();
                if (!game.Miner.Planner.HasTarget || !game.Miner.Planner.Preview.Valid) continue;
                yield return game.Press(Key.E);
                yield return null;
                yield break;
            }
            Assert.Fail($"no valid site found for {game.Miner.Planner.Active}: {game.Miner.Planner.Status}");
        }

        /// <summary>V → category of the entry → card → "Platzieren" (plan §2), then aim and confirm.</summary>
        private static IEnumerator Build(GameDriver game, string id)
        {
            yield return OpenPanel(game);
            GameDriver.ChooseBuild(id);
            yield return null;
            Assert.AreNotEqual(BuildChoice.None, game.Miner.Planner.Active, id + ": preview after Platzieren");
            yield return AimAndBuild(game);
            GameDriver.Require("Gebäude:" + id);
        }

        private static readonly string[] CategoryIds = { "logistics", "vehicles", "robots", "resources", "base", "construction", "furnishing" };

        private static GameObject Details(GameObject panel)
        {
            var detail = GameDriver.Child(panel, UI.BuildPanel.DetailName);
            Assert.IsNotNull(detail, "Detailansicht fehlt");
            return detail;
        }

        [UnityTest]
        public IEnumerator Pnl01_CategoriesShowOnlyTheirCardsAndEveryCardShowsNameCostUnlockAndStatusForFree()
        {
            using var game = new GameDriver();
            yield return game.Load();
            long credits = game.Miner.Elevator.Freight.Credits;
            yield return OpenPanel(game);
            var panel = GameDriver.Require("Baupanel");
            Assert.IsNotEmpty(GameDriver.TextOf(panel, "Guthaben"));
            var place = GameDriver.Require(UI.BuildPanel.PlaceName);
            Assert.IsNotNull(GameDriver.Child(place, "Bautisch"));
            Assert.IsNotNull(GameDriver.Child(place, "Bild"));
            GameDriver.Require("Abbauen");
            foreach (var category in CategoryIds) GameDriver.Require("BuildCategory:" + category);
            // No card for water lines: a chain takes its medium from its source, the mast card builds both.
            var all = BuildingCatalog.Entries.Where(e => e.Offered).Select(e => e.Id)
                .Concat(ConstructionCatalog.Entries.Select(m => m.Id)).ToArray();
            for (int c = 0; c < CategoryIds.Length; c++)
            {
                GameDriver.Click("BuildCategory:" + CategoryIds[c]);
                yield return null;
                Assert.AreEqual(c, GameDriver.BuildPanel.ActiveCategory, CategoryIds[c]);
                yield return GameDriver.Evidence("panel_spielbeginn_" + (c + 1) + "_" + CategoryIds[c], .2f);
                int shown = 0;
                foreach (var id in all)
                {
                    var card = GameDriver.Find("BuildEntry:" + id);
                    bool mine = UI.BuildPanel.CategoryOf(id) == c;
                    Assert.AreEqual(mine, card != null, $"{id} in {CategoryIds[c]}");
                    if (!mine) continue;
                    shown++;
                    foreach (var child in new[] { "Name", "Kosten", "Freischaltung", "Status" })
                        Assert.IsNotEmpty(GameDriver.TextOf(card, child), $"{id}: {child}");
                    Assert.IsNotNull(GameDriver.Child(card, "Bild").GetComponent<Image>().sprite, id + ": picture");
                }
                Assert.Greater(shown, 0, CategoryIds[c]);
                Assert.IsNull(GameDriver.Find("BuildEntry:waterbeam"), CategoryIds[c] + ": water lines have no card of their own");
            }
            // Selecting a card fills the detail view and never starts a preview or costs anything.
            foreach (var id in Ids)
            {
                var card = GameDriver.SelectBuild(id);
                yield return null;
                Assert.IsNotNull(GameDriver.Find("Baupanel"), id + ": a click only selects");
                Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active, id);
                Assert.AreEqual(id, GameDriver.BuildPanel.SelectedId);
                var detail = Details(panel);
                Assert.AreEqual(GameDriver.TextOf(card, "Name"), GameDriver.TextOf(detail, "Name"), id);
                foreach (var child in new[] { "Zweck", "Kosten", "Freischaltung", "Stellfläche" })
                    Assert.IsNotEmpty(GameDriver.TextOf(detail, child), $"{id}: detail {child}");
            }
            // The beam licence is sold aboard the station: no card, and the mast names that place. The elevator is display only.
            Assert.IsNull(GameDriver.Find("BuildEntry:beam"), "no licence card");
            GameDriver.SelectBuild("mast");
            yield return null;
            GameDriver.Require("BuildingUpgrade:beam");
            GameDriver.SelectBuild("elevatorBase");
            yield return null;
            Assert.IsFalse(GameDriver.Require("Platzieren").GetComponent<Button>().interactable, "display only");
            Assert.IsFalse(GameDriver.Require("HotbarZuweisen").GetComponent<Button>().interactable, "display only");
            yield return game.Press(Key.Escape);
            Assert.IsNull(GameDriver.Find("Baupanel"), "Esc closes");
            Assert.AreEqual(credits, game.Miner.Elevator.Freight.Credits);
            // The last category and card are remembered while the game runs.
            yield return OpenPanel(game);
            Assert.AreEqual((int)BuildingCategory.Base, GameDriver.BuildPanel.ActiveCategory);
            Assert.AreEqual("elevatorBase", GameDriver.BuildPanel.SelectedId);
            yield return game.Press(Key.Escape);
        }

        [UnityTest]
        public IEnumerator Pnl02_SelectThenEnterPlacesRotateCancelAndReturnToTheDrill()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            long credits = game.Miner.Elevator.Freight.Credits;
            yield return OpenPanel(game);
            GameDriver.SelectBuild("robot");
            yield return null;
            Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active, "a click only selects");
            Assert.AreEqual("robot", GameDriver.BuildPanel.SelectedId);
            yield return game.Press(Key.Enter);
            Assert.IsNull(GameDriver.Find("Baupanel"), "Enter places and closes the panel");
            Assert.AreEqual(BuildChoice.Robot, game.Miner.Planner.Active);
            float yaw = game.Miner.Planner.Yaw;
            yield return game.Press(Key.R);
            Assert.AreEqual(15, Mathf.DeltaAngle(yaw, game.Miner.Planner.Yaw), .1f, "R turns by 15 degrees");
            yield return game.Press(Key.Escape);
            Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active);
            yield return game.Press(Key.Digit1);
            Assert.IsTrue(game.Miner.Equipment.HoldsTool);
            Assert.AreEqual(credits, game.Miner.Elevator.Freight.Credits);
            Assert.AreEqual(0, game.Miner.Precision.Count);
        }

        [UnityTest]
        public IEnumerator Pnl03_ADoubleClickPlacesAndConfirmingBuildsExactlyOneAndChargesOnce()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            long credits = game.Miner.Elevator.Freight.Credits;
            yield return OpenPanel(game);
            GameDriver.SelectBuild("robot");
            yield return null;
            Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active, "first click selects");
            // Second click on the same card within BuildPanel.DoubleClickSeconds.
            GameDriver.Click("BuildEntry:robot");
            yield return null;
            Assert.AreEqual(BuildChoice.Robot, game.Miner.Planner.Active, "double click places");
            Assert.IsNull(GameDriver.Find("Baupanel"));
            Assert.AreEqual(credits, game.Miner.Elevator.Freight.Credits, "choosing is free");
            yield return AimAndBuild(game);
            Assert.AreEqual(1, game.Miner.Precision.Count);
            Assert.AreEqual(credits - game.Miner.Precision.Spec.Price, game.Miner.Elevator.Freight.Credits);
            Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active, "without a depot one robot is the limit: the mode ends");
        }

        [UnityTest]
        public IEnumerator Pnl04_TheHotbarOverlayPinsAnEntryShowsItsTileAndRemovesIt()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            long credits = game.Miner.Elevator.Freight.Credits;
            const int slot = 8; // key 9
            yield return OpenPanel(game);
            var panel = GameDriver.Require("Baupanel");
            GameDriver.SelectBuild("buffer");
            yield return null;
            yield return GameDriver.Evidence("panel_karte_pufferlager_gewaehlt", .2f);
            GameDriver.Click("HotbarZuweisen");
            yield return null;
            var overlay = GameDriver.Require("HotbarZuweisung");
            yield return GameDriver.Evidence("panel_hotbar_zuweisen", .2f);
            Assert.IsFalse(Details(panel).activeInHierarchy, "the overlay replaces the detail view");
            Assert.IsTrue(GameDriver.BuildPanel.Modal);
            for (int i = 0; i < Player.Hotbar.MaxSlots; i++) GameDriver.Require("HotbarSlot:" + i);
            // The build plan slot is locked and names why.
            GameDriver.Click("HotbarSlot:" + Player.Hotbar.BuildPlanSlot);
            yield return null;
            Assert.IsNull(game.Miner.Pins.Get(Player.Hotbar.BuildPlanSlot));
            Assert.AreEqual(UI.Localization.Text("hotbar.slotReserved"), GameDriver.TextOf(overlay, "Hinweis"));
            // Assign to slot 9 (index 8): the hotbar shows the pinned entry there.
            GameDriver.Click("HotbarSlot:" + slot);
            yield return null;
            Assert.AreEqual("buffer", game.Miner.Pins.Get(slot));
            var entry = game.Miner.Equipment.Entries[slot];
            Assert.AreEqual(Player.HotbarKind.Pin, entry.Kind);
            Assert.AreEqual("buffer", entry.Pin);
            string caption = UI.HotbarView.PinCaption("buffer");
            var filledSlot = GameDriver.Require(UI.BuildPanel.SlotPrefix + slot);
            Assert.AreEqual(caption, GameDriver.TextOf(filledSlot, "Inhalt"));
            var thumbnail = GameDriver.Child(filledSlot, "Bild").GetComponent<Image>();
            Assert.IsTrue(thumbnail.enabled);
            Assert.AreSame(UI.HotbarView.PinIcon("buffer"), thumbnail.sprite);
            // Esc only leaves the overlay (EarthMining asks BuildPanel.Modal), a second Esc closes the panel.
            yield return game.Press(Key.Escape);
            Assert.IsNotNull(GameDriver.Find("Baupanel"), "Esc in the overlay keeps the build plan open");
            Assert.IsTrue(Details(panel).activeInHierarchy, "back to the detail view");
            Assert.AreEqual("9", GameDriver.TextOf(GameDriver.Require(UI.BuildPanel.PinName), "Belegung"));
            Assert.IsFalse(GameDriver.BuildPanel.HotbarOverlayOpen);
            yield return game.Press(Key.Escape);
            Assert.IsNull(GameDriver.Find("Baupanel"));
            yield return null;
            // The HUD hotbar shows the pinned entry on its tile.
            var bars = Object.FindObjectsByType<UI.HotbarView>(FindObjectsSortMode.None).Where(v => v.isActiveAndEnabled).ToArray();
            Assert.IsNotEmpty(bars, "a hotbar is on screen");
            // The small HUD tiles show the picture of the pinned entry, the large ones of the inventory also its name.
            var picture = UI.HotbarView.PinIcon("buffer");
            Assert.IsNotNull(picture, "the pinned entry has a picture");
            foreach (var bar in bars)
            {
                var tile = bar.transform.GetChild(slot);
                Assert.IsTrue(tile.GetComponentsInChildren<TextMeshProUGUI>(true).Any(t => t.text == caption) ||
                    tile.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i => i.enabled && i.sprite == picture), "the hotbar tile shows the pin");
            }
            // Remove it again through the overlay.
            yield return OpenPanel(game);
            Assert.AreEqual("buffer", GameDriver.BuildPanel.SelectedId, "the last card is remembered");
            GameDriver.Click("HotbarZuweisen");
            yield return null;
            GameDriver.Click("HotbarEntfernen");
            yield return null;
            Assert.IsNull(game.Miner.Pins.Get(slot));
            Assert.AreEqual(-1, game.Miner.Pins.SlotOf("buffer"));
            Assert.AreNotEqual(Player.HotbarKind.Pin, game.Miner.Equipment.Entries[slot].Kind);
            GameDriver.Click("HotbarZurück");
            yield return null;
            Assert.IsTrue(Details(panel).activeInHierarchy, "back to the detail view");
            yield return game.Press(Key.Escape);
            Assert.IsNull(GameDriver.Find("Baupanel"));
            Assert.AreEqual(credits, game.Miner.Elevator.Freight.Credits, "pinning is free");
            // A display-only entry cannot be pinned.
            yield return OpenPanel(game);
            GameDriver.SelectBuild("elevatorBase");
            yield return null;
            GameDriver.Click("HotbarZuweisen");
            yield return null;
            Assert.IsNull(GameDriver.Find("HotbarZuweisung"));
        }

        [UnityTest]
        public IEnumerator Pnl06_ReturningFromAShortcutNeverStartsAPreviewAndThePadReachesRemove()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return OpenPanel(game);
            GameDriver.SelectBuild("buffer");
            yield return null;
            yield return game.Press(Key.M);
            yield return game.Press(Key.Digit9);
            Assert.AreEqual("buffer", game.Miner.Pins.Get(8));
            var events = UnityEngine.EventSystems.EventSystem.current;
            events.SetSelectedGameObject(GameDriver.Require("HotbarZurück"));
            yield return game.Press(Key.Enter);
            Assert.IsFalse(GameDriver.BuildPanel.HotbarOverlayOpen);
            Assert.AreEqual(FieldMenu.Build, game.Miner.Menu);
            Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active);

            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                IEnumerator Tap(GamepadButton button)
                {
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return null;
                    yield return null;
                }
                yield return Tap(GamepadButton.West);
                Assert.IsTrue(GameDriver.BuildPanel.HotbarOverlayOpen);
                Assert.AreEqual(UI.BuildPanel.SlotPrefix + "8", events.currentSelectedGameObject.name);
                yield return Tap(GamepadButton.DpadDown);
                Assert.AreEqual(UI.BuildPanel.UnpinName, events.currentSelectedGameObject.name);
                yield return Tap(GamepadButton.South);
                Assert.IsNull(game.Miner.Pins.Get(8));
                yield return Tap(GamepadButton.East);
                Assert.IsFalse(GameDriver.BuildPanel.HotbarOverlayOpen);
                Assert.AreEqual(FieldMenu.Build, game.Miner.Menu);
                Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active);
                yield return Tap(GamepadButton.South);
                Assert.AreEqual(BuildChoice.Buffer, game.Miner.Planner.Active);
                yield return Tap(GamepadButton.East);
                Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active);
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
            }
        }

        [UnityTest]
        public IEnumerator Pnl05_TheConstructionCategoryListsTheEightPartsWithPicturePriceAndNumbers()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return OpenPanel(game);
            var panel = GameDriver.Require("Baupanel");
            GameDriver.Click("BuildCategory:construction");
            yield return null;
            Assert.AreEqual(12, ConstructionCatalog.Entries.Count);
            foreach (var module in ConstructionCatalog.Entries)
            {
                var card = GameDriver.Require("BuildEntry:" + module.Id);
                Assert.AreEqual(UI.Localization.Text(module.NameKey), GameDriver.TextOf(card, "Name"), module.Id);
                Assert.AreEqual(module.Price, GameDriver.NumberIn(GameDriver.TextOf(card, "Kosten")), module.Id + ": price");
                Assert.IsNotEmpty(GameDriver.TextOf(card, "Freischaltung"), module.Id);
                Assert.IsNotNull(GameDriver.Child(card, "Bild").GetComponent<Image>().sprite, module.Id + ": picture");
                var numbers = card.GetComponentsInChildren<Transform>().Where(t => t.name == "Wert").ToArray();
                Assert.IsNotEmpty(numbers, module.Id + ": at least one number");
                foreach (var number in numbers) Assert.IsNotEmpty(GameDriver.TextOf(number.gameObject, "Zahl"), module.Id);
                GameDriver.Click("BuildEntry:" + module.Id);
                yield return null;
                var detail = Details(panel);
                Assert.AreEqual(UI.Localization.Text(module.PurposeKey), GameDriver.TextOf(detail, "Zweck"), module.Id);
                Assert.IsNotEmpty(GameDriver.TextOf(detail, "Stellfläche"), module.Id);
            }
            Assert.IsNull(GameDriver.Find("BuildEntry:hopper"), "only the active category is shown");
            yield return game.Press(Key.Escape);
        }

        [UnityTest]
        public IEnumerator Geb01_EveryNewBuildingCanBePlacedAndSurvivesSaveLoad(
            [Values("workshop", "sorter", "buffer", "pumphub", "survey", "teleporter")] string id)
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            long credits = game.Miner.Elevator.Freight.Credits;
            yield return Build(game, id);
            Assert.Less(game.Miner.Elevator.Freight.Credits, credits, "building costs credits");
            Vector3 position = GameDriver.Require("Gebäude:" + id).transform.position;
            yield return game.EvidenceOfBuilding("modell_" + id, GameDriver.Require("Gebäude:" + id).transform, id == "workshop" ? 2.2f : 1);
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                game.Miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), game.Miner.Crew.Status);
                yield return game.Load();
                game.Miner.Crew.Load(path);
                yield return null;
                var restored = GameDriver.Require("Gebäude:" + id);
                Assert.Less(Vector3.Distance(position, restored.transform.position), .05f);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        /// <summary>Stands in front of a placed building, looking at it, and presses E.</summary>
        private static IEnumerator UseBuilding(GameDriver game, string id)
        {
            var building = GameDriver.Require("Gebäude:" + id).transform;
            Vector3 up = building.up;
            Vector3 eye = building.position + building.forward * 2.6f + up * 1.2f;
            game.Miner.Place(Station.CrewLocation.Planet, eye,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(building.position - eye, up).normalized, up));
            yield return new WaitForSeconds(.4f);
            yield return game.Press(Key.E);
        }

        [UnityTest]
        public IEnumerator Geb02_ESorterOpensItsRulesAndSwitchesBetweenSortingAndSplitting()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "sorter");
            yield return UseBuilding(game, "sorter");
            yield return null;
            Assert.AreEqual(FieldMenu.Building, game.Miner.Menu, "E at the sorter opens its window (#246)");
            GameDriver.Require(PlanetHarvest.UI.SorterScreen.PartName);
            int id = game.Miner.Device.Id;
            var sorter = game.Miner.Buildings.Ledger.Find(id);
            Assert.IsNotNull(sorter);
            Assert.IsFalse(SorterRules.Splits(sorter.Config), "a new sorter sorts");
            Assert.IsNull(GameDriver.Find(PlanetHarvest.UI.SorterScreen.RatioName), "no slider while it sorts");

            // The centre of every painted socket must be inside its actual trigger on the glass.
            var port = PlanetHarvest.UI.DeviceArtLibrary.Get("Sortierer/Outlet");
            Assert.IsNotNull(port);
            for (int i = 0; i < SorterRules.Outlets; i++)
            {
                var control = GameDriver.Require(PlanetHarvest.UI.SorterScreen.MaterialPrefix + i).GetComponent<PlanetHarvest.UI.CasingDropdown>();
                Assert.AreSame(port, control.Symbol.sprite);
                Assert.AreSame(control.Symbol, control.Button.targetGraphic);
                var socket = control.Symbol.rectTransform;
                var area = (RectTransform)control.transform;
                Assert.IsTrue(area.rect.Contains(area.InverseTransformPoint(socket.TransformPoint(socket.rect.center))), control.name);
            }

            // Sorting: B names the first material on the page of the window, then takes the rest from A.
            yield return Choose(PlanetHarvest.UI.SorterScreen.MaterialsOption);
            GameDriver.Click(PlanetHarvest.UI.CasingPick.RowName + 0);
            yield return null;
            Assert.AreEqual(0, SorterRules.Mask(sorter.Config, 1), "a tick alone changes nothing");
            GameDriver.Click(PlanetHarvest.UI.CasingPick.ApplyName);
            yield return null;
            Assert.AreEqual(SorterMode.Filter, SorterRules.Mode(sorter.Config, 1), "the ticked materials are named when they are applied");
            Assert.AreNotEqual(0, SorterRules.Mask(sorter.Config, 1));
            yield return Choose(PlanetHarvest.UI.SorterScreen.RestOption);
            Assert.AreEqual(SorterMode.Rest, SorterRules.Mode(sorter.Config, 1));
            Assert.AreEqual(SorterMode.Filter, SorterRules.Mode(sorter.Config, 0), "one outlet takes the rest");
            yield return GameDriver.Evidence("Geb02_Sortieren");

            // Splitting: half and half, then the handles by key and by pointer.
            GameDriver.Click(PlanetHarvest.UI.SorterScreen.SplitButton);
            yield return null;
            Assert.IsTrue(SorterRules.Splits(sorter.Config));
            Assert.IsNull(GameDriver.Find(PlanetHarvest.UI.SorterScreen.MaterialPrefix + 1), "the rows of sorting are gone");
            AssertRatio(sorter, 50, 50, 0);
            var events = UnityEngine.EventSystems.EventSystem.current;
            var right = new UnityEngine.EventSystems.AxisEventData(events) { moveDir = UnityEngine.EventSystems.MoveDirection.Right };
            UnityEngine.EventSystems.ExecuteEvents.Execute(GameDriver.Require(PlanetHarvest.UI.RatioBar.HandlePrefix + 0), right,
                UnityEngine.EventSystems.ExecuteEvents.moveHandler);
            yield return null;
            AssertRatio(sorter, 55, 45, 0);
            Drag(1, .8f);
            yield return null;
            AssertRatio(sorter, 55, 25, 20);
            Drag(0, .7f);
            yield return null;
            AssertRatio(sorter, 70, 10, 20);
            Assert.AreEqual(PlanetHarvest.UI.Localization.Format("unit.percent", 70), GameDriver.Child(GameDriver.Require("Seite:Splitten"), "Prozent")
                .GetComponent<TMPro.TextMeshProUGUI>().text);
            yield return GameDriver.Evidence("Geb02_Splitten");
            GameDriver.Click(PlanetHarvest.UI.SorterScreen.ThirdsButton);
            yield return null;
            AssertRatio(sorter, 34, 33, 33);

            GameDriver.Click(PlanetHarvest.UI.SorterScreen.SortButton);
            yield return null;
            Assert.IsFalse(SorterRules.Splits(sorter.Config));
            Assert.AreEqual(SorterMode.Rest, SorterRules.Mode(sorter.Config, 1), "the sorting rules came back");
            yield return game.Press(Key.Escape);
            Assert.AreEqual(FieldMenu.Closed, game.Miner.Menu);
        }

        /// <summary>Opens the row of outlet B and takes an entry of its list.</summary>
        private static IEnumerator Choose(int option)
        {
            GameDriver.Click(PlanetHarvest.UI.SorterScreen.MaterialPrefix + 1);
            yield return null;
            GameDriver.Click(PlanetHarvest.UI.CasingDropdown.OptionName + option);
            yield return null;
        }

        private static void AssertRatio(Building sorter, int a, int b, int c)
        {
            Assert.AreEqual(a, SorterRules.Percent(sorter.Config, 0), "outlet A");
            Assert.AreEqual(b, SorterRules.Percent(sorter.Config, 1), "outlet B");
            Assert.AreEqual(c, SorterRules.Percent(sorter.Config, 2), "outlet C");
        }

        /// <summary>Takes a handle of the ratio slider with the pointer and lets go at a place on the bar (0 … 1).</summary>
        private static void Drag(int handle, float place)
        {
            var slider = GameDriver.Require(PlanetHarvest.UI.SorterScreen.RatioName);
            var bar = (RectTransform)GameDriver.Child(slider, "Leiste").transform;
            Vector2 At(float x) => RectTransformUtility.WorldToScreenPoint(null, bar.TransformPoint(bar.rect.xMin + x * bar.rect.width, bar.rect.center.y, 0));
            var grip = (RectTransform)GameDriver.Require(PlanetHarvest.UI.RatioBar.HandlePrefix + handle).transform;
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {
                button = UnityEngine.EventSystems.PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, grip.TransformPoint(grip.rect.center))
            };
            UnityEngine.EventSystems.ExecuteEvents.Execute(slider, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
            pointer.position = At(place);
            UnityEngine.EventSystems.ExecuteEvents.Execute(slider, pointer, UnityEngine.EventSystems.ExecuteEvents.dragHandler);
            UnityEngine.EventSystems.ExecuteEvents.Execute(slider, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
        }

        [UnityTest]
        public IEnumerator Geb03_TheBufferStoresAndReturnsTheBackpack()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "buffer");
            Assert.IsTrue(game.Miner.Inventory.TryAdd(MaterialId.Soil, 7 * GameDriver.Unit));
            yield return UseBuilding(game, "buffer");
            Assert.AreEqual(FieldMenu.Building, game.Miner.Menu, "E opens the window and moves nothing");
            Assert.AreEqual(7 * GameDriver.Unit, game.Miner.Inventory.Amount);
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(0, game.Miner.Inventory.Amount, "E again stores the backpack");
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(7 * GameDriver.Unit, game.Miner.Inventory.AmountOf(MaterialId.Soil));
        }

        [UnityTest]
        public IEnumerator Geb04_ThePumpHubMakesThePumpFasterAndTheSurveyStationNamesAFind()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            Assert.AreEqual(-1, game.Miner.Buildings.HubLevel);
            yield return Build(game, "pumphub");
            yield return null;
            Assert.AreEqual(0, game.Miner.Buildings.HubLevel, "every pump runs faster");
            yield return Build(game, "survey");
            yield return UseBuilding(game, "survey");
            GameDriver.Click(UI.BuildingScreen.MainButton);
            yield return null;
            var names = game.Miner.Elevator.Freight.Program.Materials.Select(m => m.Id.Name()).ToArray();
            Assert.IsTrue(names.Any(n => game.Miner.BuildMessage.Contains(n)), game.Miner.BuildMessage);
        }

        [UnityTest]
        public IEnumerator Geb05_BuildingUpgradesAreBoughtOnceAndHaveAnEffect()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            // The hub's second level opens later than the "mid" state ends.
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().SetCampaignStage(UpgradeLicenses.LicenseContracts("pumphub", 1)));
            yield return Build(game, "pumphub");
            yield return null;
            Assert.AreEqual(0, game.Miner.Buildings.HubLevel);
            long credits = game.Miner.Elevator.Freight.Credits;
            // Without the licence the building names the upgrade room of the station and sells nothing.
            game.Miner.Licenses.Restore(null);
            var ledger = game.Miner.Buildings.Ledger;
            int id = Enumerable.Range(0, ledger.Count).Select(i => ledger[i]).First(b => b.Kind == BuildingKind.PumpHub).Id;
            Assert.IsFalse(game.Miner.Buildings.TryUpgrade(id), "licence missing");
            Assert.AreEqual(credits, game.Miner.Elevator.Freight.Credits);
            Assert.AreEqual(0, game.Miner.Buildings.HubLevel);
            Vector3 position = game.Player.transform.position;
            Quaternion rotation = game.Player.transform.rotation;
            Assert.IsFalse(game.Miner.ChooseLicense("pumphub"), "not on the planet");
            yield return EarthEquipmentTests.TeleportToBank(game.Miner, Station.StationDesk.Machines);
            game.Miner.OpenDesk(Station.StationDesk.Machines);
            yield return null;
            Assert.IsTrue(game.Miner.ChooseLicense("pumphub"), game.Miner.BuildMessage);
            Assert.AreEqual(credits - UpgradeLicenses.LicensePrice("pumphub", 1), game.Miner.Elevator.Freight.Credits);
            Assert.AreEqual(0, game.Miner.Buildings.HubLevel, "the licence alone changes no device");
            game.Miner.CloseMenu();
            game.Miner.Place(Station.CrewLocation.Planet, position, rotation);
            yield return new WaitForSeconds(.5f);
            credits = game.Miner.Elevator.Freight.Credits;
            // The upgrade sits in the building's own window as well as in the build plan.
            yield return UseBuilding(game, "pumphub");
            GameDriver.Click(UI.BuildingScreen.UpgradeButton);
            yield return null;
            Assert.Less(game.Miner.Elevator.Freight.Credits, credits);
            yield return null;
            Assert.AreEqual(1, game.Miner.Buildings.HubLevel, "level 2 pumps faster");
        }

        [UnityTest]
        public IEnumerator Trk01_TractorBeamV2ReachesFartherAndCarriesFaster()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var beams = game.Miner.Beams;
            float range = beams.PortRange;
            var throughput = beams.GetType().GetProperty("LumpsPerMinute");
            Assert.IsNotNull(throughput, "BeamNetwork.LumpsPerMinute fehlt (Vergleich V1/V2)");
            float rate = (float)throughput.GetValue(beams);
            // The licence is sold at the beam desk of the station, nowhere else.
            int license = beams.License;
            Assert.IsFalse(game.Miner.ChooseLicense("beam"), "not on the planet");
            yield return EarthEquipmentTests.TeleportToBank(game.Miner, Station.StationDesk.Beam);
            game.Miner.OpenDesk(Station.StationDesk.Beam);
            yield return null;
            Assert.IsTrue(game.Miner.ChooseLicense("beam"), game.Miner.BuildMessage);
            Assert.AreEqual(license + 1, beams.License);
            game.Miner.CloseMenu();
            yield return null;
            Assert.Greater(beams.PortRange, range * 1.2f);
            Assert.Greater((float)throughput.GetValue(beams), rate * 1.2f);
        }

        /// <summary>
        /// Hall frame of the built workshop (x right, z front, origin at the floor centre): its model; the scene root
        /// stands at the middle of the front edge.
        /// </summary>
        private static Transform Hall()
        {
            var model = GameDriver.Require("Gebäude:workshop").transform.Find("Modell");
            Assert.IsNotNull(model, "Gebäude:workshop/Modell fehlt");
            return model;
        }

        private static bool InBay(Vector3 world) => WorkshopLayout.InBay(Hall().InverseTransformPoint(world));

        /// <summary>Stands in front of the console inside the hall, looking down at it (plan §4: the workshop is operated there).</summary>
        private static IEnumerator AtConsole(GameDriver game)
        {
            var hall = Hall();
            var console = GameDriver.Require("Gebäude:workshop." + BuildingModels.ConsoleName).transform;
            Vector3 up = hall.up;
            game.Miner.Place(Station.CrewLocation.Planet, console.position + hall.forward * 1.7f + up * 1.25f,
                Quaternion.LookRotation(-hall.forward, up));
            yield return new WaitForSeconds(.5f);
            game.Look(35);
            yield return null;
        }

        /// <summary>E at the console: the workshop screen opens.</summary>
        private static IEnumerator OpenWorkshop(GameDriver game)
        {
            yield return AtConsole(game);
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(FieldMenu.Building, game.Miner.Menu, $"E at the console opens the workshop: {game.Miner.BuildMessage}");
        }

        private static IEnumerator WaitForPlace(GameDriver game, VehicleKind kind)
        {
            for (float end = Time.time + 4; Time.time < end && !game.Miner.Vehicles.OrderPlace(kind, out _, out _);) yield return null;
            Assert.IsTrue(game.Miner.Vehicles.OrderPlace(kind, out _, out _),
                $"the order got its place: {game.Miner.Vehicles.OrderStatusKey(kind)}");
        }

        [UnityTest]
        public IEnumerator Wrk01_TheWorkshopBuildsTheBikeInItsBayAndThePlayerDrivesItOutOfTheGate()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "workshop");
            game.Miner.GetComponent<DeveloperMode>().SetCredits(100000);
            var bay = game.Miner.Vehicles;
            const VehicleKind kind = VehicleKind.HoverBike;
            Assert.IsFalse(bay.Owned(kind));

            // From outside the hall the same window opens (#246).
            var hall = Hall();
            Vector3 outside = hall.TransformPoint(new Vector3(0, 1.25f, WorkshopLayout.HallHalfDepth + 2));
            game.Miner.Place(Station.CrewLocation.Planet, outside, Quaternion.LookRotation(-hall.forward, hall.up));
            game.Look(0);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(FieldMenu.Building, game.Miner.Menu, "the workshop opens from outside, too");
            GameDriver.Require(UI.WorkshopScreen.PartName);
            var order = GameDriver.Require("Vehicle:HoverBike");
            Assert.IsNotNull(GameDriver.Child(order, "Bild"), "the bike is part of the order key");
            Assert.IsNotNull(GameDriver.Child(order, "Hebebühne"));
            Assert.IsFalse(GameDriver.Child(order, "Montage").activeSelf, "no build progress before the order");
            yield return game.Press(Key.Escape);

            yield return OpenWorkshop(game);
            long credits = game.Miner.Elevator.Freight.Credits;
            int price = VehicleBay.Spec(kind).Price;
            var events = UnityEngine.EventSystems.EventSystem.current;
            events.SetSelectedGameObject(order);
            GameDriver.Click("Vehicle:HoverBike");
            GameDriver.Click("Vehicle:HoverBike");
            yield return null;
            Assert.IsTrue(GameDriver.Child(order, "Montage").activeSelf, "the lift shows the open order");
            var cancel = GameDriver.Require("VehicleCancel:HoverBike");
            Assert.IsNotNull(GameDriver.Child(cancel, "Stopptaste"));
            Assert.AreSame(cancel, events.currentSelectedGameObject, "focus stays on this lift when the order is accepted");
            Assert.AreEqual(credits - price, game.Miner.Elevator.Freight.Credits, "charged once, with the order");
            yield return game.Press(Key.Escape);

            // The bike is built in the bay: its picture stands there, the vehicle is not owned before the release.
            yield return WaitForPlace(game, kind);
            Assert.IsTrue(bay.OrderPlace(kind, out Vector3 place, out _));
            Assert.IsTrue(InBay(place), "the bay inside the hall");
            Assert.IsFalse(bay.Owned(kind), "not owned while it is built");
            yield return null;
            Assert.IsTrue(bay.Assembly.Visible(kind), "the growing bike is shown");
            GameDriver.Require(AssemblyView.Prefix + kind);
            Assert.AreEqual(0, bay.Assembly.Drones(kind), "no drones inside the hall");
            yield return game.EvidenceFrom("werkstatt_bucht_fertigung", hall.TransformPoint(new Vector3(5.2f, 3.3f, 4.6f)), place + hall.up);
            for (float end = Time.time + 12; Time.time < end && !bay.Owned(kind);) yield return null;
            Assert.IsTrue(bay.Owned(kind), $"released: {bay.OrderStatusKey(kind)}");
            yield return null;   // the body takes its parked pose with the next frame
            yield return null;
            Assert.AreEqual(credits - price, game.Miner.Elevator.Freight.Credits, "exactly once");
            var body = bay.Body(kind);
            Assert.IsTrue(InBay(body.position), $"the finished bike stands in the bay (hall frame {Hall().InverseTransformPoint(body.position)}, order place {Hall().InverseTransformPoint(place)})");
            Assert.IsFalse(bay.Assembly.Visible(kind), "the picture is gone");
            yield return game.EvidenceFrom("werkstatt_bucht_fahrzeug_fertig", hall.TransformPoint(new Vector3(5.2f, 3.3f, 4.6f)), place + hall.up);

            // Board with E and drive out through the gate.
            game.Miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(0, bay.Rider(kind), "boarded with E");
            yield return game.HoldFor(4, Key.W);
            Vector3 driver = Hall().InverseTransformPoint(game.Player.transform.position);
            Assert.Less(driver.x, -WorkshopLayout.HallHalfWidth - 1, $"the driver left through the gate (hall frame {driver})");
            Assert.Less(Mathf.Abs(driver.z - WorkshopLayout.GateCentreZ), WorkshopLayout.GateWidth * .5f + 3, "on the gate axis");
            yield return game.EvidenceFrom("werkstatt_tor_offen", Hall().TransformPoint(new Vector3(-16, 4.5f, 10)),
                Hall().TransformPoint(new Vector3(-7, 2, -1)));
        }

        [UnityTest]
        public IEnumerator Wrk05_AVehicleStageIsBoughtAboardTheStationAndTheWorkshopCardShowsIt()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "workshop");
            game.Miner.GetComponent<DeveloperMode>().SetCredits(100000);
            var bay = game.Miner.Vehicles;
            var freight = game.Miner.Elevator.Freight;
            const VehicleKind kind = VehicleKind.HoverBike;
            yield return OpenWorkshop(game);
            GameDriver.Click("Vehicle:HoverBike");
            yield return null;
            yield return game.Press(Key.Escape);
            for (float end = Time.time + 14; Time.time < end && !bay.Owned(kind);) yield return null;
            Assert.IsTrue(bay.Owned(kind), $"the bike was built: {bay.OrderStatusKey(kind)}");
            Assert.IsTrue(VehicleBay.Spec(kind).Upgradable);
            int level = bay.Level(kind);
            int price = VehicleBay.Spec(kind).UpgradePrice(level);
            Assert.Greater(price, 0, "a next stage exists");

            // The workshop sells no stages: the card names the upgrade room and its button does nothing.
            yield return OpenWorkshop(game);
            var card = GameDriver.Require("Fahrzeugkarte:" + kind);
            Assert.AreEqual(UI.Localization.Text("vehicle.stagesAboard"), GameDriver.TextOf(card, "Stufe"));
            string stage = GameDriver.TextOf(card, "Besitz");
            long credits = freight.Credits;
            Assert.IsFalse(GameDriver.Require("Vehicle:HoverBike").GetComponent<Button>().interactable, "owned: nothing to buy here");
            Assert.IsFalse(game.Miner.UpgradeVehicle(kind), "stages are sold aboard the station");
            Assert.AreEqual(level, bay.Level(kind));
            Assert.AreEqual(credits, freight.Credits);
            yield return game.Press(Key.Escape);

            yield return EarthEquipmentTests.TeleportToBank(game.Miner, Station.StationDesk.Vehicles);
            game.Miner.OpenDesk(Station.StationDesk.Vehicles);
            yield return null;
            Assert.IsFalse(game.Miner.OrderVehicle(VehicleKind.HoverHauler), "no vehicle is sold aboard");
            Assert.IsTrue(game.Miner.UpgradeVehicle(kind), game.Miner.BuildMessage);
            Assert.AreEqual(level + 1, bay.Level(kind));
            Assert.AreEqual(credits - price, freight.Credits, "charged once");
            game.Miner.CloseMenu();
            game.Miner.ArriveAt(Station.CrewLocation.Planet);
            yield return new WaitForSeconds(.5f);
            yield return OpenWorkshop(game);
            Assert.AreNotEqual(stage, GameDriver.TextOf(GameDriver.Require("Fahrzeugkarte:" + kind), "Besitz"), "the card shows the new stage");
            yield return game.Press(Key.Escape);
        }

        [UnityTest]
        public IEnumerator Wrk02_LoadingDuringABuildJobKeepsThePlaceDeliversAndChargesExactlyOnce()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "workshop");
            const VehicleKind kind = VehicleKind.HoverBike;
            yield return OpenWorkshop(game);
            long before = game.Miner.Elevator.Freight.Credits;
            GameDriver.Click("Vehicle:HoverBike");
            yield return null;
            long after = game.Miner.Elevator.Freight.Credits;
            Assert.AreEqual(before - VehicleBay.Spec(kind).Price, after);
            Assert.IsFalse(game.Miner.Vehicles.Owned(kind), "the job takes a moment");
            yield return game.Press(Key.Escape);
            yield return WaitForPlace(game, kind);
            Assert.IsTrue(game.Miner.Vehicles.OrderPlace(kind, out Vector3 place, out Quaternion facing));
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                game.Miner.Crew.Save(path);
                yield return game.Load();
                game.Miner.Crew.Load(path);
                yield return null;
                var bay = game.Miner.Vehicles;
                Assert.IsFalse(bay.Owned(kind), "still being built after the load");
                Assert.IsTrue(bay.OrderPlace(kind, out Vector3 loaded, out Quaternion loadedFacing), "the place is saved");
                Assert.Less(Vector3.Distance(place, loaded), .01f, "the same place");
                Assert.Less(Quaternion.Angle(facing, loadedFacing), .1f);
                for (float end = Time.time + 15; Time.time < end && !bay.Owned(kind);) yield return null;
                Assert.IsTrue(bay.Owned(kind), $"the job finishes after loading: {bay.OrderStatusKey(kind)}");
                yield return null;
                yield return null;
                Assert.IsTrue(InBay(bay.Body(kind).position), $"in the bay (hall frame {Hall().InverseTransformPoint(bay.Body(kind).position)})");
                yield return new WaitForSeconds(1);
                Assert.AreEqual(after, game.Miner.Elevator.Freight.Credits);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        [UnityTest]
        public IEnumerator Wrk03_APlayerInTheBayHoldsTheFinishedVehicleUntilTheBayIsClear()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "workshop");
            const VehicleKind kind = VehicleKind.HoverBike;
            var bay = game.Miner.Vehicles;
            yield return OpenWorkshop(game);
            long before = game.Miner.Elevator.Freight.Credits;
            GameDriver.Click("Vehicle:HoverBike");
            yield return null;
            yield return game.Press(Key.Escape);
            yield return WaitForPlace(game, kind);
            Assert.IsTrue(bay.OrderPlace(kind, out Vector3 place, out Quaternion facing));

            // The player walks into the bay while the bike is built: it is finished but not released into them.
            var hall = Hall();
            game.Miner.Place(Station.CrewLocation.Planet, place + hall.up * 1.25f, facing);
            yield return new WaitForSeconds(VehicleOrders.AssemblyDuration(kind) + 3);
            Assert.IsTrue(InBay(game.Miner.CrewPosition), "the player still stands in the bay");
            Assert.IsFalse(bay.Owned(kind), "nothing appears inside the player");
            Assert.AreEqual("order.blockedBay", bay.OrderStatusKey(kind), "the reason is visible");
            Assert.AreEqual(before - VehicleBay.Spec(kind).Price, game.Miner.Elevator.Freight.Credits, "charged once");

            yield return AtConsole(game);
            for (float end = Time.time + 8; Time.time < end && !bay.Owned(kind);) yield return null;
            Assert.IsTrue(bay.Owned(kind), $"released once the bay is clear: {bay.OrderStatusKey(kind)}");
            yield return null;
            yield return null;
            Assert.IsTrue(InBay(bay.Body(kind).position));
            Assert.AreEqual(before - VehicleBay.Spec(kind).Price, game.Miner.Elevator.Freight.Credits, "still exactly once");
        }

        [UnityTest]
        public IEnumerator Wrk04_DronesAssembleAHeavyVehicleInFrontOfTheHallAndALoadInTheMiddleKeepsTheStep()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var developer = game.Miner.GetComponent<DeveloperMode>();
            const VehicleKind kind = VehicleKind.GiantDrill;
            // Only the stage: the "end" state would already own every vehicle.
            var stages = game.Miner.Elevator.Freight;
            for (int stage = stages.CompletedContracts + 1; !VehicleBay.Unlocked(kind, stages) && stage <= stages.Program.Contracts.Count; stage++)
                Assert.IsTrue(developer.SetCampaignStage(stage));
            developer.SetCredits(100000);
            yield return null;
            Assert.IsTrue(VehicleBay.Unlocked(kind, game.Miner.Elevator.Freight), "the giant drill is unlocked");
            yield return Build(game, "workshop");
            developer.SetCredits(100000);
            var bay = game.Miner.Vehicles;
            Assert.IsFalse(bay.Owned(kind));
            yield return OpenWorkshop(game);
            long before = game.Miner.Elevator.Freight.Credits;
            int price = VehicleBay.Spec(kind).Price;
            GameDriver.Click("Vehicle:" + kind);
            yield return null;
            Assert.AreEqual(before - price, game.Miner.Elevator.Freight.Credits, "charged with the order");
            yield return game.Press(Key.Escape);

            // The zone lies on the gate axis beyond the apron, not at a place the player chose.
            yield return WaitForPlace(game, kind);
            Assert.IsTrue(bay.OrderPlace(kind, out Vector3 place, out Quaternion facing));
            Vector3 zone = Hall().InverseTransformPoint(place);
            Assert.Less(zone.x, -WorkshopLayout.HallHalfWidth - WorkshopLayout.ApronDepth, $"in front of the apron (hall frame {zone})");
            yield return null;
            Assert.IsTrue(bay.Assembly.Visible(kind));
            var picture = GameDriver.Require(AssemblyView.Prefix + kind);
            Assert.IsNotNull(GameDriver.Child(picture, AssemblyView.ZoneName), "the zone is marked");
            int drones = bay.Assembly.Drones(kind);
            Assert.GreaterOrEqual(drones, AssemblyPhases.MinDrones, "at least two build drones");
            Assert.AreEqual(drones, picture.GetComponentsInChildren<Transform>().Count(t => t.name == AssemblyView.DroneName));
            // Free camera beside the zone, the hall with its gate behind it.
            Vector3 watch = Hall().TransformPoint(zone + new Vector3(-9, 8, 17)), centre = place + Hall().up * 2;
            yield return game.EvidenceFrom("montage_1_" + AssemblyPhases.PhaseOf(bay.OrderProgress(kind), out _), watch, centre);

            // Phases in order while the vehicle grows; it is owned by nobody until the release.
            var phase = AssemblyPhases.PhaseOf(bay.OrderProgress(kind), out _);
            int revealed = bay.Assembly.Revealed(kind, out int groups);
            Assert.Greater(groups, 1, "the model is split into part groups");
            float total = bay.OrderTotal(kind);
            Assert.AreEqual(VehicleOrders.AssemblyDuration(kind), total, .01f);
            while (bay.OrderProgress(kind) < AssemblyPhases.ChassisStart + .12f)
            {
                var now = AssemblyPhases.PhaseOf(bay.OrderProgress(kind), out _);
                Assert.GreaterOrEqual((int)now, (int)phase, "phases never go back");
                phase = now;
                int shown = bay.Assembly.Revealed(kind, out _);
                Assert.GreaterOrEqual(shown, revealed, "parts are only added");
                revealed = shown;
                Assert.IsFalse(bay.Owned(kind));
                yield return null;
            }
            Assert.AreEqual(AssemblyPhase.Chassis, AssemblyPhases.PhaseOf(bay.OrderProgress(kind), out _), "the chassis phase");
            Assert.Greater(revealed, 0, "the first groups stand");
            yield return game.EvidenceFrom("montage_2_" + AssemblyPhases.PhaseOf(bay.OrderProgress(kind), out _), watch, centre);

            // Save in the chassis phase, load: the same place and the same step, charged once.
            float progress = bay.OrderProgress(kind);
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                game.Miner.Crew.Save(path);
                yield return game.Load();
                game.Miner.Crew.Load(path);
                yield return null;
                yield return null;
                bay = game.Miner.Vehicles;
                Assert.IsFalse(bay.Owned(kind));
                Assert.IsTrue(bay.OrderPlace(kind, out Vector3 loaded, out Quaternion loadedFacing));
                Assert.Less(Vector3.Distance(place, loaded), .01f, "the same zone after the load");
                Assert.Less(Quaternion.Angle(facing, loadedFacing), .1f);
                Assert.AreEqual(progress, bay.OrderProgress(kind), .05f, "the same step");
                Assert.AreEqual(AssemblyPhase.Chassis, AssemblyPhases.PhaseOf(bay.OrderProgress(kind), out _));
                Assert.IsTrue(bay.Assembly.Visible(kind));
                Assert.AreEqual(drones, bay.Assembly.Drones(kind));
                Assert.AreEqual(AssemblyPhases.RevealedGroups(bay.OrderProgress(kind), groups), bay.Assembly.Revealed(kind, out _),
                    "the picture is a function of the saved progress");
                bool sawSuperstructure = false, sawDepart = false;
                for (float end = Time.time + total + 10; Time.time < end && !bay.Owned(kind);)
                {
                    var now = AssemblyPhases.PhaseOf(bay.OrderProgress(kind), out _);
                    if (now == AssemblyPhase.Superstructure && !sawSuperstructure && bay.OrderProgress(kind) < AssemblyPhases.DepartStart - .2f)
                    {
                        // A picture in the middle of the superstructure phase.
                        while (bay.OrderProgress(kind) < AssemblyPhases.SuperstructureStart + .2f) yield return null;
                        yield return game.EvidenceFrom("montage_3_" + now, watch, centre);
                    }
                    if (now == AssemblyPhase.Depart && !sawDepart) yield return game.EvidenceFrom("montage_4_" + now, watch, centre);
                    sawSuperstructure |= now == AssemblyPhase.Superstructure;
                    sawDepart |= now == AssemblyPhase.Depart;
                    yield return null;
                }
                Assert.IsTrue(bay.Owned(kind), $"released after the assembly: {bay.OrderStatusKey(kind)}");
                yield return game.EvidenceFrom("montage_5_freigegeben", watch, centre);
                yield return null;
                yield return null;
                Assert.IsTrue(sawSuperstructure && sawDepart, "superstructure and drone departure were shown");
                Assert.Less(Vector3.Distance(bay.Body(kind).position, place), 1.5f, "the vehicle stands where it was assembled");
                Assert.IsFalse(bay.Assembly.Visible(kind));
                yield return new WaitForSeconds(1);
                Assert.AreEqual(before - price, game.Miner.Elevator.Freight.Credits, "exactly once");
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        private static readonly int TintId = Shader.PropertyToID("_Tint");

        /// <summary>Renderers below a root whose tint is clearly red (the demolish marking).</summary>
        private static int RedRenderers(Transform root)
        {
            var block = new MaterialPropertyBlock();
            int red = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.HasPropertyBlock()) continue;
                renderer.GetPropertyBlock(block);
                if (!block.HasColor(TintId)) continue;
                Color tint = block.GetColor(TintId);
                if (tint.r > tint.g + .35f && tint.r > tint.b + .35f) red++;
            }
            return red;
        }

        // The context line above the backpack bar names the mode and its target; the key list repeats single words of it,
        // so the longest text with the part is the line.
        private static string HudLineWith(string part) => Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None)
            .Where(t => t.isActiveAndEnabled && t.text.Contains(part)).Select(t => t.text).OrderByDescending(t => t.Length).FirstOrDefault();

        [UnityTest]
        public IEnumerator Dem01_TheDemolishModeMarksTheAimedBuildingRedAndRemovesItExactlyOnce()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            yield return Build(game, "buffer");
            var standing = miner.Buildings.Ledger[miner.Buildings.Ledger.Count - 1];
            int id = standing.Id;
            Assert.AreEqual(BuildingKind.Buffer, standing.Kind);
            miner.Inventory.Resize(100 * GameDriver.Unit);
            Assert.IsTrue(miner.Inventory.TryAdd(MaterialId.Stone, 3 * GameDriver.Unit));
            // E opens the window, E again stores the backpack, Esc closes the window (#246)
            yield return UseBuilding(game, "buffer");
            yield return game.Press(Key.E);
            yield return game.Press(Key.Escape);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);
            Assert.AreEqual(3 * GameDriver.Unit, miner.Buildings.Hint(id).Stored, "3 m³ stored");
            Assert.AreEqual(0, miner.Inventory.AmountOf(MaterialId.Stone));
            var root = miner.Buildings.RootOf(id);
            Assert.AreEqual(0, RedRenderers(root), "nothing is marked outside the mode");

            // N on foot starts the mode; the aimed building is described and tinted as a whole.
            game.Look(8);
            yield return game.Press(Key.N);
            Assert.IsTrue(miner.Demolishing, "N starts the demolish mode");
            yield return null;
            var aim = miner.DemolishAim;
            Assert.AreEqual(DemolishKind.Building, aim.Kind, "the buffer is the target");
            Assert.AreEqual(id, aim.Id);
            Assert.IsTrue(aim.Allowed);
            int refund = standing.Entry.Invested(standing.Level);
            Assert.AreEqual(refund, aim.Refund, "100 % of what was paid");
            Assert.AreEqual(3 * GameDriver.Unit, aim.Content);
            Assert.AreEqual(ContentDestination.Backpack, aim.Destination);
            Assert.AreSame(root, miner.DemolishMarked);
            int all = root.GetComponentsInChildren<Renderer>().Count(r => r.sharedMaterial && r.sharedMaterial.HasProperty(TintId));
            Assert.Greater(all, 0);
            Assert.AreEqual(all, miner.DemolishTintedCount, "every renderer of the building carries the tint");
            Assert.AreEqual(all, RedRenderers(root), "red as a whole");
            string name = UI.Localization.Text(standing.Entry.NameKey);
            // The HUD refreshes a dozen times a second: wait for its line.
            string hud = null;
            for (float end = Time.time + 1; Time.time < end && (hud == null || !hud.Contains(name));)
            {
                yield return null;
                hud = HudLineWith(UI.Localization.Text("demolish.title"));
            }
            Assert.IsNotNull(hud, "the HUD shows the mode");
            StringAssert.Contains(name, hud);
            StringAssert.Contains(refund + " Cr", hud);
            yield return GameDriver.Evidence("abbau_gebaeude_rot_markiert", .2f);

            // Looking away takes the marking off at once.
            game.Look(-85);
            yield return null;
            yield return null;
            Assert.AreEqual(DemolishKind.None, miner.DemolishAim.Kind);
            Assert.IsNull(miner.DemolishMarked);
            Assert.AreEqual(0, RedRenderers(root), "the tint is gone with the target");
            Assert.IsNotNull(miner.Buildings.Ledger.Find(id));

            // Two triggers in one frame: one building less, one refund, the content in the backpack.
            game.Look(8);
            yield return null;
            yield return null;
            Assert.AreEqual(id, miner.DemolishAim.Id, "aimed again");
            long credits = miner.Elevator.Freight.Credits;
            int count = miner.Buildings.Ledger.Count;
            Assert.IsTrue(miner.DemolishAimed(), "removed");
            Assert.IsFalse(miner.DemolishAimed(), "the second trigger of the same frame does nothing");
            Assert.IsNull(miner.Buildings.Ledger.Find(id));
            Assert.AreEqual(count - 1, miner.Buildings.Ledger.Count, "exactly one object less");
            Assert.AreEqual(credits + refund, miner.Elevator.Freight.Credits, "one refund");
            Assert.AreEqual(3 * GameDriver.Unit, miner.Inventory.AmountOf(MaterialId.Stone), "the content is back in the backpack");
            yield return game.PressMouse(MouseButton.Left);
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(credits + refund, miner.Elevator.Freight.Credits, "still one refund");
            Assert.IsTrue(miner.Demolishing, "the mode stays on after a removal");

            // Esc ends the mode instead of pausing.
            yield return game.Press(Key.Escape);
            Assert.IsFalse(miner.Demolishing);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu, "Esc ended the mode, not the game");
        }

        [UnityTest]
        public IEnumerator Dem02_ThePanelButtonStartsTheModeWithoutRemovingAndTheElevatorIsProtected()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            yield return Build(game, "buffer");
            int id = miner.Buildings.Ledger[miner.Buildings.Ledger.Count - 1].Id;
            // stand in front of the buffer; E opens its window (#246), Esc closes it again
            yield return UseBuilding(game, "buffer");
            yield return game.Press(Key.Escape);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);
            game.Look(8);
            long credits = miner.Elevator.Freight.Credits;
            yield return OpenPanel(game);
            GameDriver.Click(UI.BuildPanel.DemolishName);
            yield return null;
            Assert.IsTrue(miner.Demolishing, "the button starts the mode");
            Assert.AreEqual(FieldMenu.Closed, miner.Menu, "the panel closed");
            yield return null;
            yield return null;
            Assert.IsNotNull(miner.Buildings.Ledger.Find(id), "starting the mode removes nothing");
            Assert.AreEqual(credits, miner.Elevator.Freight.Credits);
            Assert.AreEqual(id, miner.DemolishAim.Id, "the building in front is marked");

            // V goes back to the build plan and ends the mode.
            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
            Assert.IsFalse(miner.Demolishing, "the build plan ends the mode");
            Assert.IsNull(miner.DemolishMarked);
            GameDriver.Click(UI.BuildPanel.DemolishName);
            yield return null;
            Assert.IsTrue(miner.Demolishing);

            // The space elevator: named, locked, never tinted, and a click keeps everything.
            var elevator = miner.Elevator;
            Vector3 up = (elevator.transform.position - miner.Planet.transform.position).normalized;
            Vector3 side = Vector3.Cross(up, Vector3.right).normalized;
            DemolishTarget seen = default;
            for (int i = 0; i < 24 && seen.Kind != DemolishKind.Protected; i++)
            {
                float distance = elevator.PlatformRadius + 3 - i * .75f;
                Vector3 eye = elevator.transform.position + side * distance + up * 1.6f;
                miner.Place(Station.CrewLocation.Planet, eye, Quaternion.LookRotation(-side, up));
                game.Look(i % 2 == 0 ? 10 : 35);
                yield return new WaitForSeconds(.3f);
                seen = miner.DemolishAim;
            }
            Assert.AreEqual(DemolishKind.Protected, seen.Kind, $"the elevator is recognised (last target {seen.Kind} {seen.NameKey})");
            Assert.IsFalse(seen.Allowed);
            Assert.AreEqual(DemolishRules.ProtectedKey, seen.LockReason);
            Assert.IsNull(miner.DemolishMarked, "protected objects are not marked");
            Assert.AreEqual(0, miner.DemolishTintedCount);
            string hud = HudLineWith(UI.Localization.Text("demolish.title"));
            Assert.IsNotNull(hud);
            StringAssert.Contains(UI.Localization.Text(DemolishRules.ProtectedKey), hud);
            Assert.IsFalse(miner.DemolishAimed(), "nothing to remove");
            Assert.AreEqual(credits, miner.Elevator.Freight.Credits);
            yield return game.PressMouse(MouseButton.Right);
            Assert.IsFalse(miner.Demolishing, "RMB ends the mode");
        }

        [UnityTest]
        public IEnumerator Dem03_TheWaterPumpIsDemolishedWithItsPriceAndItsTankAndCanBeBuiltAgain()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var registry = miner.Buildings;
            var works = miner.Water;
            yield return PumpDriver.Place(game, BuildingKind.ShorePump, 0);
            int id = PumpDriver.Built;
            Assert.Greater(id, 0, $"a shore pump at the mountain lake: {PumpDriver.Refused}");
            var pump = registry.Ledger.Find(id);
            var root = registry.RootOf(id);
            // Real pumping: the water comes out of the lake's reservoir.
            yield return new WaitForSeconds(4);
            Assert.GreaterOrEqual(pump.Content.Amount, 2 * GameDriver.Unit, "two cubic metres in the tank");
            Assert.IsTrue(registry.TrySwitch(id, true), "switched off: the numbers stand still");
            long tank = pump.Content.Amount;
            long drawn = works.Drawn(0);
            Assert.AreEqual(tank, drawn, "what left the lake is in the tank");
            miner.Inventory.Resize(100 * GameDriver.Unit);
            long water = miner.Inventory.AmountOf(MaterialId.Water);
            long credits = miner.Elevator.Freight.Credits;
            int price = pump.Entry.Invested(pump.Level);
            Assert.AreEqual(60, price);

            Vector3 up = root.up;
            Vector3 eye = root.position + root.forward * 2.6f + up * 1.2f;
            miner.Place(Station.CrewLocation.Planet, eye, Quaternion.LookRotation(Vector3.ProjectOnPlane(root.position - eye, up).normalized, up));
            game.Look(8);
            yield return new WaitForSeconds(.4f);
            yield return game.Press(Key.N);
            Assert.IsTrue(miner.Demolishing);
            yield return null;
            var aim = miner.DemolishAim;
            Assert.AreEqual(DemolishKind.Building, aim.Kind, "the pump is a building like the others");
            Assert.AreEqual(id, aim.Id);
            Assert.AreEqual("building.pump", aim.NameKey);
            Assert.AreEqual(price, aim.Refund);
            Assert.AreEqual(tank, aim.Content);
            Assert.AreSame(root, miner.DemolishMarked);
            Assert.Greater(RedRenderers(root), 0, "marked red");
            Assert.IsTrue(miner.DemolishAimed(), "removed");
            Assert.IsNull(registry.Ledger.Find(id), "the pump is dismantled");
            Assert.AreEqual(credits + price, miner.Elevator.Freight.Credits, "its price back");
            Assert.AreEqual(water + tank, miner.Inventory.AmountOf(MaterialId.Water), "the tank is in the backpack");
            Assert.AreEqual(drawn, works.Drawn(0), "the lake keeps what was drawn: every cubic metre stays booked");
            Assert.IsFalse(miner.DemolishAimed(), "one refund");
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(credits + price, miner.Elevator.Freight.Credits, "one refund");

            // After the mode it is built again for the same price.
            yield return game.PressMouse(MouseButton.Right);
            Assert.IsFalse(miner.Demolishing);
            yield return PumpDriver.Place(game, BuildingKind.ShorePump, 0);
            Assert.Greater(PumpDriver.Built, 0, $"built again: {PumpDriver.Refused}");
            Assert.AreEqual(credits, miner.Elevator.Freight.Credits);
        }

        [UnityTest]
        public IEnumerator Veh03_MiningVehiclesRemoveRealTerrainAndKeepTheLedger(
            [Values("GiantDrill", "BucketWheel")] string name)
        {
            using var game = new GameDriver();
            yield return game.Load();
            Assert.IsTrue(Enum.TryParse(name, out VehicleKind kind), $"VehicleKind.{name} fehlt");
            yield return Rich(game);
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().UnlockVehicle(kind));
            yield return null;
            var body = game.Miner.Vehicles.Body(kind);
            Vector3 up = body.up;
            game.Miner.Place(Station.CrewLocation.Planet, body.position + up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(0, game.Miner.Vehicles.Rider(kind), "boarded with E");
            // Only the bucket wheel changes from drive to work mode with R first (#254) and sets its level there; the
            // giant drill has no modes and digs as it stands.
            if (HeavyControl.Profile(kind).Modes)
            {
                yield return game.Press(Key.R);
                yield return new WaitForSeconds(HeavyControl.Profile(kind).ArmSeconds + .4f);
                Assert.AreEqual(HeavyMode.Work, game.Miner.Vehicles.Mode(kind), "R sets up work mode");
            }
            // The drill drives along its nose (#464): on the level meadow it has to point into the ground first.
            if (!HeavyControl.Profile(kind).Modes) yield return game.HoldFor(2.5f, Key.C);
            var before = game.Miner.Planet.Data.Removed.ToHashSet();
            long cargo = game.Miner.Vehicles.Cargo(kind).Amount;
            yield return game.HoldFor(6, Key.F, Key.W);
            var dug = game.Miner.Planet.Data.Removed.Where(c => !before.Contains(c)).ToArray();
            if (kind != VehicleKind.BucketWheel)
            {
                Assert.Greater(dug.Length, 200, "large excavation");
                yield break;
            }
            // Plan 3.4 (bench rule): the excavator sets its working level on the even parking site and never cuts a
            // cell whose centre lies below it. On a level meadow there is little above the level, so the amount is
            // not the measure here; the level and the ledger are.
            float level = game.Miner.Vehicles.WorkLevel(kind);
            Assert.Greater(level, 0, "working level set on the even stand");
            int cellSize = game.Miner.Planet.CellSize;
            foreach (var cell in dug)
                Assert.IsTrue(StripBench.MayRemove(cell, level, cellSize), $"{cell} lies below the working level {level:0.00}");
            Assert.AreEqual(cargo + dug.Length * HarvestInventory.CubicMetre, game.Miner.Vehicles.Cargo(kind).Amount,
                "every removed cell is booked once into the hold");
        }
    }
}
