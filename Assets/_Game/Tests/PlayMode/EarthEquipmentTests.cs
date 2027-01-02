using System.Collections;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    public class EarthEquipmentTests
    {
        [UnityTest]
        public IEnumerator HotbarHoldsOnlyToolsAndTheDrillMines()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
                yield return new WaitForSeconds(.4f);
                var mining = Object.FindFirstObjectByType<EarthMining>();
                InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.down });
                yield return new WaitForSeconds(.8f);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                Assert.AreEqual(MaterialId.Soil, mining.Target);
                // At the start (fixed slots, ENTSCHEIDUNGEN.md #174): the hand drill on key 1, the build plan on key 7,
                // every other slot empty; no dynamite any more (Plan 3.3: starter stock 0, sold from contract 3). The
                // shoulders skip the empty slots and only mark the build plan (it opens with LMB, V or 7).
                Assert.AreEqual(0, Consumables.StarterDynamite);
                Assert.AreEqual(Hotbar.MaxSlots, mining.Equipment.Entries.Count);
                Assert.AreEqual(HotbarKind.Tool, mining.Equipment.Entries[0].Kind);
                Assert.AreEqual(HotbarKind.BuildTool, mining.Equipment.Entries[Hotbar.BuildPlanSlot].Kind);
                for (int i = 1; i < Hotbar.MaxSlots; i++)
                    if (i != Hotbar.BuildPlanSlot) Assert.AreEqual(HotbarKind.Empty, mining.Equipment.Entries[i].Kind, "slot " + i);
                yield return Press(pad, GamepadButton.RightShoulder);
                Assert.AreEqual(Hotbar.BuildPlanSlot, mining.Equipment.Slot, "RB skips the empty slots");
                Assert.IsFalse(mining.Equipment.HoldsTool, "Build plan marked: no mining");
                Assert.AreEqual(BuildChoice.None, mining.Planner.Active);
                Assert.AreEqual(FieldMenu.Closed, mining.Menu, "marking the build plan does not open it");
                yield return Press(pad, GamepadButton.LeftShoulder);
                Assert.AreEqual(0, mining.Equipment.Slot, "LB skips the empty slots back");
                Assert.IsTrue(mining.Equipment.HoldsTool);
                Assert.IsTrue(mining.Equipment.ShowingTool);
                yield return Press(pad, GamepadButton.West);
                Assert.GreaterOrEqual(mining.Inventory.AmountOf(MaterialId.Soil), HarvestInventory.CubicMetre);
                // By name: the camera below the player carries other particle systems (motes under water).
                var debris = Art.ModelLibrary.Find(mining.transform, "Abbausplitter");
                Assert.NotNull(debris);
                Assert.Greater(debris.GetComponent<ParticleSystem>().particleCount, 0);
                foreach (var entry in mining.Equipment.Entries) Assert.AreNotEqual(HotbarKind.Building, entry.Kind);
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest]
        public IEnumerator AStageCapsuleTakesOnlyItsMaterialWithEAndTheLoaderFetchesItWhenFull()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
                yield return new WaitForSeconds(.4f);
                var mining = Object.FindFirstObjectByType<EarthMining>();
                var dock = mining.Elevator;
                var freight = dock.Freight;
                const long unit = HarvestInventory.CubicMetre;
                var soil = dock.Capsule(MaterialId.Soil);
                Assert.IsNotNull(soil, "The landing stage has a container for soil");
                Assert.IsTrue(mining.Equipment.ShowingTool);
                Assert.AreEqual(1, mining.GetComponentsInChildren<Canvas>().Count(c => c.isRootCanvas), "one root canvas; moving HUD parts sit on nested ones");
                Assert.IsTrue(mining.Inventory.TryAdd(MaterialId.Soil, 5 * unit));
                Assert.IsTrue(mining.Inventory.TryAdd(MaterialId.Stone, 2 * unit));

                // Stand on the rim side of the container and look at it (the loader works on its tower side).
                Vector3 local = dock.transform.InverseTransformPoint(soil.transform.position);
                Vector3 flat = new Vector3(local.x, 0, local.z);
                yield return ShippingPlayTests.StandAndLook(mining, flat + flat.normalized * 2.4f + Vector3.up * dock.Rig.DeckHeight, soil.transform.position);
                var camera = mining.GetComponentInChildren<Camera>();
                Assert.AreSame(soil, mining.Bin, $"Camera {camera.transform.position} pointing {camera.transform.forward}");
                yield return Press(pad, GamepadButton.North);
                Assert.AreEqual(5 * unit, freight.StageLoad(MaterialId.Soil), "E loads only this material");
                Assert.AreEqual(0, mining.Inventory.AmountOf(MaterialId.Soil));
                Assert.AreEqual(2 * unit, mining.Inventory.AmountOf(MaterialId.Stone));
                Assert.AreEqual(0, freight.StageLoad(MaterialId.Stone));
                Assert.AreEqual(MaterialId.None, freight.Flying, "The loader leaves a container that is not full");
                yield return Press(pad, GamepadButton.North);
                Assert.AreEqual(5 * unit, freight.StageLoad(MaterialId.Soil), "Without its material E does nothing");
                Assert.AreEqual(MaterialId.None, freight.Flying);
                // E takes exactly what is missing; the surplus stays in the backpack instead of being sold. The size of the
                // container is the order of the stage (#564), so the test asks for it instead of naming a number.
                long order = freight.StageCapacity(MaterialId.Soil);
                Assert.Greater(order, 5 * unit, "the first press left room in the container");
                Assert.Less(order, 23 * unit, "the backpack holds more than the container still takes");
                Assert.IsTrue(mining.Inventory.TryAdd(MaterialId.Soil, 18 * unit));
                yield return Press(pad, GamepadButton.North);
                Assert.AreEqual(23 * unit - order, mining.Inventory.AmountOf(MaterialId.Soil));
                Assert.AreEqual(0, freight.SoldVolume);
                Assert.AreEqual(MaterialId.Soil, freight.Flying, "The full container goes up");
                Assert.IsFalse(mining.RequestFire(), "Not before every container is in the barrel");
                freight.Load(mining.Inventory, MaterialId.Stone);
                CannonDriver.Fill(freight);
                CannonDriver.Settle(freight);
                Assert.AreEqual(order, freight.Delivered(MaterialId.Soil));
                Assert.AreEqual(1, freight.CompletedContracts);
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        /// <summary>
        /// Teleports to the station and stands in front of a desk, looking at it: by default the tool wall (first mount), else
        /// the desk of the upgrade room that sells what the test buys next.
        /// </summary>
        internal static IEnumerator TeleportToBank(EarthMining mining, Station.StationDesk desk = Station.StationDesk.Tools)
        {
            mining.ArriveAt(Station.CrewLocation.Station);
            yield return new WaitForFixedUpdate();
            StandAt(mining, desk);
            yield return new WaitForSeconds(.2f);
        }

        /// <summary>Puts a player who is aboard in front of a desk at once (no frame passes).</summary>
        internal static void StandAt(EarthMining mining, Station.StationDesk desk)
        {
            var stand = mining.Hub.StandPose(desk);
            mining.Place(Station.CrewLocation.Station, stand.position, stand.rotation);
        }

        [UnityTest]
        public IEnumerator BackpackKeepsTheLiveSuitAndShowsTheScannerAsSoonAsItCanScan()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var dev = miner.GetComponent<Core.DeveloperMode>();
            var screen = miner.GetComponent<EarthHud>().Inventory;
            yield return game.Press(Key.I);
            Assert.IsTrue(screen.PreviewRendering);
            var view = screen.Root.gameObject;
            var suit = GameDriver.Child(view, "Vorschau");
            Assert.AreSame(DeviceArtLibrary.Get("Inventar/SuitRig"), GameDriver.Child(suit, "Anzughalter").GetComponent<UnityEngine.UI.Image>().sprite);
            Assert.IsNotNull(GameDriver.Child(suit, "Figur").GetComponent<UnityEngine.UI.RawImage>().texture);
            var slots = view.GetComponentsInChildren<Transform>().Where(t => t.name == "Ausrüstungsplatz").ToArray();
            Assert.AreEqual(3, slots.Length);
            var picture = GameDriver.Child(slots[2].gameObject, "Symbol").GetComponent<UnityEngine.UI.Image>();
            Assert.AreNotSame(GameIcons.Scanner, picture.sprite);
            Assert.IsTrue(dev.SetCampaignStage(HandToolCatalog.ScannerUnlockContracts));
            yield return new WaitForSecondsRealtime(.25f);
            Assert.AreSame(GameIcons.Scanner, picture.sprite);
            var labels = view.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Where(t => t.name == "Platzname").ToArray();
            Assert.AreEqual(Localization.Format("inv.slotLocal", HandToolCatalog.ScannerRadius), labels[2].text);
            Assert.IsTrue(dev.SetCampaignStage(miner.Elevator.Freight.Program.Contracts.Count));
            yield return new WaitForSecondsRealtime(.25f);
            Assert.AreEqual(Localization.Text("inv.slotScanner"), labels[2].text);
            yield return game.Press(Key.Escape);
            Assert.IsFalse(screen.PreviewRendering);

            // Missing art must leave all three original transfer keys available.
            var before = GameIcons.Library;
            var fallback = new GameObject("Test", typeof(RectTransform));
            try
            {
                GameIcons.Library = null;
                var panel = fallback.AddComponent<InventoryScreen>();
                panel.Initialize(miner, (RectTransform)fallback.transform);
                Assert.IsNull(GameDriver.Child(fallback, "Anzughalter"));
                Assert.IsNull(GameDriver.Child(fallback, "Ladebucht"));
                foreach (var name in new[] { "Laderaum:Einlagern", "Laderaum:Auswahl", "Laderaum:Entnehmen" })
                    Assert.IsNotNull(GameDriver.Child(fallback, name).GetComponent<UnityEngine.UI.Button>());
            }
            finally
            {
                GameIcons.Library = before;
                Object.Destroy(fallback);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator BackpackTransfersOnlyTheFilteredSampleAndThenTheWholeLoad()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var dev = miner.GetComponent<Core.DeveloperMode>();
            const Vehicles.VehicleKind hauler = Vehicles.VehicleKind.HoverHauler;
            Assert.IsTrue(dev.SetCampaignStage(miner.Elevator.Freight.Program.Contracts.Count));
            Assert.IsTrue(dev.UnlockVehicle(hauler));
            yield return null;
            var body = miner.Vehicles.Body(hauler);
            miner.Place(Station.CrewLocation.Planet, body.position + body.right * 2.5f + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(hauler, miner.HoldInReach);
            var hold = miner.Vehicles.Cargo(hauler);
            const long unit = GameDriver.Unit;
            Assert.IsTrue(miner.Inventory.TryAdd(MaterialId.Stone, 5 * unit));
            Assert.IsTrue(miner.Inventory.TryAdd(MaterialId.Water, 3 * unit));
            yield return game.Press(Key.I);
            var screen = miner.GetComponent<EarthHud>().Inventory;
            Assert.IsTrue(screen.HoldShown);
            Assert.AreSame(DeviceArtLibrary.Get("Inventar/FreightBay"), GameDriver.Require("Ladebucht").GetComponent<UnityEngine.UI.Image>().sprite);
            GameDriver.Click("Filter:2");
            Assert.AreEqual(1, screen.ResourceTiles);
            var detail = GameDriver.Require("Detailkarte");
            var action = GameDriver.Require("Laderaum:Auswahl").GetComponent<UnityEngine.UI.Button>();
            Assert.AreSame(GameDriver.Child(detail, "Probenhalter").GetComponent<UnityEngine.UI.Image>(), action.targetGraphic);
            Assert.AreSame(GameIcons.Material(MaterialId.Water), GameDriver.Child(detail, "Symbol").GetComponent<UnityEngine.UI.Image>().sprite);
            GameDriver.Click("Laderaum:Auswahl");
            Assert.AreEqual(3 * unit, hold.AmountOf(MaterialId.Water));
            Assert.AreEqual(5 * unit, miner.Inventory.Amount);
            Assert.IsFalse(action.interactable);
            Assert.AreEqual(Localization.Text("inv.noMatch"), GameDriver.TextOf(detail, "Name"));
            GameDriver.Click("Laderaum:Einlagern");
            Assert.AreEqual(Localization.Text("inv.emptyHeading"), GameDriver.TextOf(detail, "Name"));
            Assert.AreEqual(0, miner.Inventory.Amount);
            Assert.AreEqual(8 * unit, hold.Amount);
            GameDriver.Click("Laderaum:Entnehmen");
            Assert.AreEqual(0, hold.Amount);
            Assert.AreEqual(8 * unit, miner.Inventory.Amount);
            yield return game.Press(Key.Escape);
        }

        [UnityTest]
        public IEnumerator InventoryAndWorkshopUsePlayerInputAndPurchasedDrillMinesContinuously()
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
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
                yield return new WaitForSeconds(.5f);
                var mining = Object.FindFirstObjectByType<EarthMining>();
                yield return PressKey(keyboard, Key.I);
                Assert.AreEqual(FieldMenu.Inventory, mining.Menu);
                Assert.IsFalse(mining.GetComponent<RadialPlayer>().Captured);
                Assert.IsFalse(mining.EquipTool(MiningTool.Drill), "a tool is bought at its mount on the tool wall only");
                yield return PressKey(keyboard, Key.Escape);
                Assert.AreEqual(FieldMenu.Closed, mining.Menu);
                Assert.IsTrue(mining.GetComponent<RadialPlayer>().Captured);
                var freight = mining.Elevator.Freight;
                // The drill glove is sold from the tool forge stage on, and its shot pays for it.
                for (int stage = 0; stage < Progression.StageGate.ToolForge; stage++)
                {
                    CannonDriver.Fill(freight);
                    CannonDriver.Settle(freight);
                }
                Assert.AreEqual(Progression.StageGate.ToolForge, freight.CompletedContracts);
                long earned = freight.Credits;
                // The tool wall has no window (#524): standing at the drill's mount, the interact button buys it.
                yield return TeleportToBank(mining);
                var atDrill = mining.Hub.StandPose(Station.StationDesk.Tools, (int)MiningTool.Drill);
                mining.Place(Station.CrewLocation.Station, atDrill.position, atDrill.rotation);
                yield return new WaitForSeconds(.2f);
                Assert.IsTrue(mining.AtWorkshop);
                Assert.AreEqual((int)MiningTool.Drill, mining.Spot.Place);
                yield return Press(pad, GamepadButton.North);
                Assert.AreEqual(FieldMenu.Closed, mining.Menu);
                Assert.AreEqual(MiningTool.Drill, mining.Equipment.Tools.Active);
                Assert.AreEqual(earned - MiningTools.Spec(MiningTool.Drill).Price, freight.Credits);
                mining.ArriveAt(Station.CrewLocation.Planet);
                yield return new WaitForSeconds(.3f);
                // v5: the return point is on the elevator deck; the drill test needs terrain underfoot (parking site).
                var ground = mining.ParkingAnchor;
                mining.Place(Station.CrewLocation.Planet, ground.position + ground.up * 1.2f, Quaternion.LookRotation(ground.forward, ground.up));
                yield return new WaitForSeconds(.3f);
                InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.down });
                yield return new WaitForSeconds(.8f);
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                yield return new WaitForSeconds(.65f);
                Assert.GreaterOrEqual(mining.Inventory.Amount, HarvestInventory.CubicMetre * 2);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = previousRouting;
                InputSystem.settings.backgroundBehavior = previousBehavior;
                Application.runInBackground = previousBackground;
#endif
                InputSystem.RemoveDevice(pad);
            }
        }

        [UnityTest]
        public IEnumerator WorkshopUpgradesCostSharedCreditsAndSurviveSaveAndLoad()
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
            var pad = InputSystem.AddDevice<Gamepad>();
            string path = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".gz");
            try
            {
                yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
                yield return new WaitForSeconds(.5f);
                var mining = Object.FindFirstObjectByType<EarthMining>();
                var freight = mining.Elevator.Freight;
                var upgrades = mining.Equipment.Upgrades;
                Assert.AreEqual(EarthMining.PackCapacity, mining.Inventory.Capacity);
                Assert.IsFalse(mining.ChooseUpgrade(UpgradeAxis.Capacity), "Upgrades are only sold at the workbench.");
                // Real terrain only: the save checks that every booked m³ was removed from the planet.
                CannonDriver.CompleteStage(mining);
                Assert.AreEqual(1, freight.CompletedContracts);
                long earned = freight.Credits;
                // The backpack desk; the desk for tool stages stands beside it, within reach.
                yield return TeleportToBank(mining, Station.StationDesk.Pack);
                Assert.IsTrue(mining.AtWorkshop);
                yield return Press(pad, GamepadButton.North);
                Assert.AreEqual(FieldMenu.Workshop, mining.Menu);
                yield return PressKey(keyboard, Key.Digit6);
                Assert.AreEqual(1, upgrades.Level(UpgradeAxis.Capacity));
                Assert.AreEqual(upgrades.Capacity, mining.Inventory.Capacity);
                Assert.Greater(mining.Inventory.Capacity, EarthMining.PackCapacity);
                // Plan 3.3: key 4 buys the next stage of the tool in hand (the hand drill).
                var tools = mining.Equipment.Tools;
                Assert.AreEqual(MiningTool.Pick, tools.Active);
                yield return PressKey(keyboard, Key.Digit4);
                Assert.AreEqual(1, tools.Level(MiningTool.Pick));
                long spent = upgrades.Catalog.Step(UpgradeAxis.Capacity, 1).Price + MiningTools.StagePrice(MiningTool.Pick, 1);
                Assert.AreEqual(earned - spent, freight.Credits);
                yield return PressKey(keyboard, Key.Escape);
                mining.ArriveAt(Station.CrewLocation.Planet);
                Harvest(mining.Planet, mining.Inventory, MaterialId.Stone, mining.Inventory.Capacity / HarvestInventory.CubicMetre);

                mining.Crew.Save(path);
                Assert.IsTrue(System.IO.File.Exists(path), mining.Crew.Status);
                long capacity = mining.Inventory.Capacity;
                // Reset the player's state, then load: levels, the bigger pack and its contents return.
                mining.Equipment.Upgrades.Restore(new int[UpgradeCatalog.AxisCount], null);
                tools.RestoreLevels(null);
                mining.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), mining.Crew.Status);
                Assert.AreEqual(1, upgrades.Level(UpgradeAxis.Capacity));
                Assert.AreEqual(1, tools.Level(MiningTool.Pick));
                Assert.AreEqual(capacity, mining.Inventory.Capacity);
                Assert.AreEqual(capacity, mining.Inventory.AmountOf(MaterialId.Stone));
                Assert.AreEqual(earned - spent, freight.Credits);
            }
            finally
            {
                System.IO.File.Delete(path);
                System.IO.File.Delete(path + ".bak");
                InputSystem.RemoveDevice(keyboard);
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = previousRouting;
                InputSystem.settings.backgroundBehavior = previousBehavior;
                Application.runInBackground = previousBackground;
#endif
                InputSystem.RemoveDevice(pad);
            }
        }

        [UnityTest]
        public IEnumerator UpgradedRadiusCutsMoreTerrainWithExactBooking()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var moon = mining.Planet;
            var changes = new System.Collections.Generic.List<Vector3Int>();
            // Core shell above the indestructible heart (the centre itself can no longer be mined).
            var basePack = new HarvestInventory(4000 * HarvestInventory.CubicMetre);
            var upgradedPack = new HarvestInventory(basePack.Capacity);
            DrillStroke.Cut(moon, basePack, new Vector3Int(-10, 24, 0), Vector3.up, DrillProfile.Bowl, 1, _ => false, changes);
            int baseCells = changes.Count;
            DrillStroke.Cut(moon, upgradedPack, new Vector3Int(10, 24, 0), Vector3.up, DrillProfile.Bowl, 1.65f, _ => false, changes);
            int upgradedCells = changes.Count;
            Assert.Greater(upgradedCells, baseCells);
            Assert.AreEqual(baseCells * HarvestInventory.CubicMetre, basePack.Amount);
            Assert.AreEqual(upgradedCells * HarvestInventory.CubicMetre, upgradedPack.Amount);
            Assert.AreEqual(moon.Data.InitialCount - baseCells - upgradedCells, moon.Data.SolidCount);
        }

        /// <summary>Mines exactly the given volume of one material on the far side of the planet into a pack.</summary>
        internal static void Harvest(VoxelPlanet moon, HarvestInventory into, MaterialId material, long cubicMetres)
        {
            var scoop = new HarvestInventory(cubicMetres * HarvestInventory.CubicMetre);
            var changes = new System.Collections.Generic.List<Vector3Int>();
            int r = moon.Data.Radius;
            Vector3 spawn = moon.Earth.SpawnDirection;
            for (int x = -r; x < r && scoop.Free > 0; x++)
            for (int y = -r; y < r && scoop.Free > 0; y++)
            for (int z = -r; z < r && scoop.Free > 0; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (Vector3.Dot(cell, spawn) > -8 || moon.Data.MaterialAt(cell) != material) continue;
                DrillStroke.Cut(moon, scoop, cell, Vector3.up, DrillProfile.Bowl, 1, c => moon.Data.MaterialAt(c) != material, changes);
            }
            Assert.AreEqual(0, scoop.Free, $"Not enough {material} found.");
            Assert.AreEqual(scoop.Amount, scoop.TransferTo(into, material));
        }

        private static IEnumerator PressKey(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            Assert.IsTrue(keyboard[key].isPressed, $"Synthetic {key} was not delivered. Device enabled={keyboard.enabled}, focus={Application.isFocused}.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private static IEnumerator Press(Gamepad pad, GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }
    }
}
