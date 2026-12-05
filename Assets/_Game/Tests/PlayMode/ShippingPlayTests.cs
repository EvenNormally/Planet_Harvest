using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Acceptance of shipping, container yard, unlocks, hotbar and inventory navigation on the real planet with the
    /// normal player input (synthetic gamepad / keyboard).
    /// </summary>
    public class ShippingPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.4f);
        }

        /// <summary>Stands the player on the deck at a local elevator point and turns towards a world target.</summary>
        private static IEnumerator StandAndLook(EarthMining mining, Vector3 local, Vector3 target)
        {
            var root = mining.Elevator.transform;
            var body = mining.GetComponent<Rigidbody>();
            Vector3 feet = root.TransformPoint(local);
            Vector3 up = root.up;
            Vector3 facing = Vector3.ProjectOnPlane(target - feet, up).normalized;
            body.position = feet + up * 1.15f;
            body.rotation = Quaternion.LookRotation(facing, up);
            body.linearVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator MixedBackpackIsSortedAtTheHopperAndTheTerminalShipsTheContract()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            string path = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".gz");
            try
            {
                yield return Load();
                var mining = Object.FindFirstObjectByType<EarthMining>();
                var elevator = mining.Elevator;
                var freight = elevator.Freight;
                // Real terrain only, so the full material balance of the save can be checked afterwards.
                EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, MaterialId.Soil, 8);
                EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, MaterialId.Stone, 5);
                EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, MaterialId.IronOre, 2);
                // Stand on the inner walkway in front of the intake plot (towards the tower) and look at the hopper.
                var intake = elevator.Rig.IntakeSlot.Value;
                Vector3 stand = intake.Rotation * Vector3.forward * (elevator.Rig.TowerFoot + 4f) + Vector3.up * elevator.Rig.DeckHeight;
                yield return StandAndLook(mining, stand, elevator.IntakePoint);
                Assert.IsTrue(mining.AtIntake, "The crosshair rests on the intake hopper");
                // Hold E (gamepad Y): the ring fills, then the backpack is sorted.
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                float until = Time.time + 2;
                bool ringShown = false;
                while (Time.time < until && mining.Inventory.Amount > 0)
                {
                    yield return null;
                    ringShown |= mining.UnloadProgress > 0 && mining.UnloadProgress < 1;
                }
                InputSystem.QueueStateEvent(pad, new GamepadState());
                Assert.IsTrue(ringShown, "Progress ring while holding E");
                Assert.AreEqual(0, mining.Inventory.Amount, "Backpack emptied in under 2 s");
                Assert.AreEqual(8 * Unit, freight.Container(MaterialId.Soil).Amount);
                Assert.AreEqual(5 * Unit, freight.Container(MaterialId.Stone).Amount);
                Assert.AreEqual(2 * Unit, freight.Container(MaterialId.IronOre).Amount);
                Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.IronOre), "Iron was discovered and has its container");
                yield return null;
                Assert.Greater(elevator.Stream.Flying, 0, "Material stream from the hopper to the containers");

                // Terminal at the tower foot: E opens the shipping menu, "Send contract" sends soil and stone.
                // On the inner walkway at +x (beside the cabin portal), looking at the tower foot.
                yield return StandAndLook(mining, new Vector3(elevator.Rig.TowerFoot + 2.5f, elevator.Rig.DeckHeight, 0),
                    elevator.transform.position + elevator.transform.up * (elevator.Rig.DeckHeight + 1.5f));
                Assert.IsTrue(mining.AtTerminal, "Tower foot is the terminal");
                yield return Press(pad, GamepadButton.North);
                Assert.AreEqual(FieldMenu.Shipping, mining.Menu);
                var menu = mining.GetComponent<ShippingMenu>();
                yield return null;
                Assert.AreEqual(3, menu.RowCount, "Soil, stone and the discovered iron");
                var selected = EventSystem.current.currentSelectedGameObject;
                Assert.IsNotNull(selected, "The contract button has the focus");
                yield return Press(pad, GamepadButton.South);
                Assert.AreEqual(MaterialId.Soil, freight.Flying);
                CollectionAssert.AreEqual(new[] { MaterialId.Stone }, freight.Queue);
                Assert.AreEqual(2 * Unit, freight.Container(MaterialId.IronOre).Amount, "Iron is not part of the landing contract");
                yield return Press(pad, GamepadButton.East);
                Assert.AreEqual(FieldMenu.Closed, mining.Menu);
                yield return new WaitForSeconds(EarthFreight.LegSeconds * 4 + .5f);
                Assert.AreEqual(8 * Unit, freight.Delivered(MaterialId.Soil));
                Assert.AreEqual(5 * Unit, freight.Delivered(MaterialId.Stone));
                Assert.AreEqual(8 + 12, freight.Credits, "8 m³ soil à 1 + 5 m³ stone à 2.5 = 20.5 → 20 credits");
                Assert.AreEqual(13 * Unit, freight.Contracts.CurrentProgress);
                Assert.AreEqual(2, freight.Arrivals);
                // Full balance: every booked m³ was removed from the planet exactly once (save validates it).
                mining.Crew.Save(path);
                Assert.AreEqual(Localization.Text("crew.saved"), mining.Crew.Status, "Material balance of the save");
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
                System.IO.File.Delete(path);
                System.IO.File.Delete(path + ".bak");
            }
        }

        [UnityTest]
        public IEnumerator DeckContainersLeaveWalkwaysAndThePlayerWalksEverywhere()
        {
            yield return Load();
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var elevator = mining.Elevator;
            var rig = elevator.Rig;
            var root = elevator.transform;
            var freight = elevator.Freight;
            Assert.NotNull(rig, "Model v4 loaded");
            Assert.AreEqual(2, rig.Ramps.Count, "Two ramps");
            Assert.GreaterOrEqual(rig.Slots.Count, 16, "Plots for every material plus reserve");
            Assert.IsTrue(rig.IntakeSlot.HasValue, "Intake hopper plot");
            foreach (var spec in freight.Program.Materials) freight.Unlocks.Unlock(spec.Id);
            yield return new WaitForSeconds(Logistics.EarthElevator.LandingSeconds + .2f);
            var size = Logistics.EarthElevator.ContainerSize;
            float inner = rig.RingRadius - size.y * .5f, outer = rig.RingRadius + size.y * .5f;
            Assert.GreaterOrEqual(inner - rig.TowerFoot, 3f, "Walkway between tower foot and containers");
            Assert.GreaterOrEqual(elevator.PlatformRadius - .3f - outer, 2.5f, "Walkway between containers and rim");
            var plots = new List<Vector2>();
            foreach (var plot in rig.Slots) plots.Add(new Vector2(plot.Local.x, plot.Local.z));
            plots.Add(new Vector2(rig.IntakeSlot.Value.Local.x, rig.IntakeSlot.Value.Local.z));
            for (int i = 0; i < plots.Count; i++)
            {
                for (int j = i + 1; j < plots.Count; j++)
                    Assert.GreaterOrEqual(Vector2.Distance(plots[i], plots[j]) * inner / rig.RingRadius - size.x, 1.5f - .02f, $"Gap {i}/{j}");
                foreach (var ramp in rig.Ramps)
                    Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(plots[i].x, plots[i].y) * Mathf.Rad2Deg, ramp.Yaw)), 20, $"Plot {i} blocks a ramp");
            }
            // Every unlocked container stands on its deck plot (not on the ground).
            for (int i = 0; i < elevator.SlotCount; i++)
                Assert.AreEqual(rig.DeckHeight, root.InverseTransformPoint(elevator.Slot(i).position).y, .05f, $"Container {i} on the deck");

            float innerWalk = (rig.TowerFoot + inner) * .5f, outerWalk = (outer + elevator.PlatformRadius - .3f) * .5f;
            // Headroom: nothing lower than 2.6 m above the walkways.
            for (float a = 0; a < 360; a += 5)
                foreach (float r in new[] { innerWalk, outerWalk })
                {
                    Vector3 deck = root.TransformPoint(Quaternion.Euler(0, a, 0) * Vector3.forward * r + Vector3.up * (rig.DeckHeight + .2f));
                    Assert.IsFalse(Physics.Raycast(deck, root.up, 2.4f, ~(1 << 2), QueryTriggerInteraction.Ignore), $"Low ceiling at {a}° r {r:F1}");
                }

            Vector3 RampPoint(Logistics.RampSet ramp, float along)
            {
                Vector3 foot = root.InverseTransformPoint(ramp.Foot);
                Vector3 rim = Quaternion.Euler(0, ramp.Yaw, 0) * Vector3.forward * (elevator.PlatformRadius - 1);
                return Vector3.Lerp(foot + (foot - rim).normalized * 1.5f, rim, along);
            }
            var main = rig.Ramps[0];
            var rear = rig.Ramps[1];
            // Up the main ramp, once around the tower, once along the rim, between two neighbours, down the rear ramp.
            var route = new List<Vector3>();
            for (float t = 0; t <= 1.001f; t += .2f) route.Add(RampPoint(main, t));
            for (float a = 0; a <= 360; a += 12) route.Add(Quaternion.Euler(0, a, 0) * Vector3.forward * innerWalk);
            for (float a = 0; a <= 360; a += 8) route.Add(Quaternion.Euler(0, a, 0) * Vector3.forward * outerWalk);
            var first = rig.Slots[0];
            Logistics.DeckSlot neighbour = rig.Slots[1];
            foreach (var plot in rig.Slots)
                if (plot.Index != first.Index && Mathf.Abs(Mathf.DeltaAngle(plot.Angle, first.Angle)) <
                    Mathf.Abs(Mathf.DeltaAngle(neighbour.Angle, first.Angle))) neighbour = plot;
            float gapAngle = first.Angle + Mathf.DeltaAngle(first.Angle, neighbour.Angle) * .5f;
            route.Add(Quaternion.Euler(0, gapAngle, 0) * Vector3.forward * outerWalk);
            route.Add(Quaternion.Euler(0, gapAngle, 0) * Vector3.forward * innerWalk);
            route.Add(Quaternion.Euler(0, gapAngle, 0) * Vector3.forward * outerWalk);
            for (float a = gapAngle; Mathf.Abs(Mathf.DeltaAngle(a, rear.Yaw)) > 8; a += Mathf.Sign(Mathf.DeltaAngle(gapAngle, rear.Yaw)) * 8)
                route.Add(Quaternion.Euler(0, a, 0) * Vector3.forward * outerWalk);
            for (float t = 1; t >= -.001f; t -= .2f) route.Add(RampPoint(rear, t));
            yield return Walk(mining, route, "deck", true);
            // Back up the rear ramp and down the main ramp.
            var back = new List<Vector3>();
            for (float t = 0; t <= 1.001f; t += .2f) back.Add(RampPoint(rear, t));
            for (float a = rear.Yaw; Mathf.Abs(Mathf.DeltaAngle(a, main.Yaw)) > 8; a += 8) back.Add(Quaternion.Euler(0, a, 0) * Vector3.forward * outerWalk);
            for (float t = 1; t >= -.001f; t -= .2f) back.Add(RampPoint(main, t));
            yield return Walk(mining, back, "ramps", true);
        }

        /// <summary>Drives the player capsule through local waypoints with the normal physics; fails when it gets stuck.</summary>
        internal static IEnumerator Walk(EarthMining mining, List<Vector3> localPoints, string label, bool anySurface = false)
        {
            var root = mining.Elevator.transform;
            var body = mining.GetComponent<Rigidbody>();
            Vector3 centre = mining.Planet.transform.position;
            Vector3 Ground(Vector3 local)
            {
                Vector3 world = root.TransformPoint(local);
                Vector3 up = (world - centre).normalized;
                if (anySurface)
                {
                    // Deck, ramps or terrain: the highest walkable surface below a point 12 m up (the player is skipped).
                    float nearest = float.MaxValue;
                    foreach (var hit in Physics.RaycastAll(world + up * 12, -up, 40, ~(1 << 2), QueryTriggerInteraction.Ignore))
                        if (hit.rigidbody != body && hit.distance < nearest) nearest = hit.distance;
                    Assert.Less(nearest, float.MaxValue, $"Surface at {local}");
                    return world + up * 12 - up * nearest;
                }
                Assert.IsTrue(mining.Placement.Ground.Cast(world + up * 12, -up, 40, out float d, out _), $"Ground at {local}");
                return world + up * 12 - up * d;
            }
            Vector3 start = Ground(localPoints[0]);
            body.position = start + (start - centre).normalized * 1.2f;
            body.linearVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
            for (int i = 0; i < localPoints.Count; i++)
            {
                Vector3 target = Ground(localPoints[i]);
                float deadline = Time.time + 8;
                float bestDistance = float.MaxValue, lastProgress = Time.time;
                while (true)
                {
                    Vector3 up = (body.position - centre).normalized;
                    Vector3 toTarget = Vector3.ProjectOnPlane(target - body.position, up);
                    if (toTarget.magnitude < 1.2f) break;
                    if (toTarget.magnitude < bestDistance - .05f) { bestDistance = toTarget.magnitude; lastProgress = Time.time; }
                    Assert.Less(Time.time - lastProgress, 2.5f, $"Stuck on the {label} walk before waypoint {i} ({localPoints[i]}), at {root.InverseTransformPoint(body.position)}");
                    Assert.Less(Time.time, deadline, $"Too slow on the {label} walk to waypoint {i}");
                    body.linearVelocity = toTarget.normalized * 4.5f + up * Vector3.Dot(body.linearVelocity, up);
                    yield return new WaitForFixedUpdate();
                }
            }
        }

        [UnityTest]
        public IEnumerator NewGameShowsStartContainersAndDiscoveryLandsANewOne()
        {
            yield return Load();
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var elevator = mining.Elevator;
            var freight = elevator.Freight;
            var hud = mining.GetComponent<EarthHud>();
            for (int i = 0; i < elevator.SlotCount; i++)
            {
                var material = freight.Program.Materials[i].Id;
                bool start = material == MaterialId.Soil || material == MaterialId.Stone;
                Assert.AreEqual(start, elevator.Slot(i).gameObject.activeSelf, $"{material} visible at the start");
            }
            Assert.AreEqual(2, hud.GetComponentInChildren<OreList>(true).Count, "Ore list: soil and stone");
            int quartz = freight.Program.IndexOf(MaterialId.Quartz);
            Vector3 reserved = elevator.Slot(quartz).position;
            // Discovery: mining quartz long before its contract unlocks its container.
            EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, MaterialId.Quartz, 1);
            yield return null;
            yield return null;
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Quartz));
            Assert.IsTrue(elevator.Slot(quartz).gameObject.activeSelf);
            Assert.IsTrue(elevator.Landing(MaterialId.Quartz), "The container comes down from orbit");
            var bin = elevator.Bin(MaterialId.Quartz);
            Assert.Greater(Vector3.Distance(bin.transform.position, reserved), 2, "Still in the air");
            yield return new WaitForSeconds(EarthElevator.LandingSeconds + .2f);
            Assert.Less(Vector3.Distance(elevator.Slot(quartz).position, reserved), .01f, "Reserved slot: nothing moved");
            Assert.Less(Vector3.Distance(bin.transform.position, reserved + elevator.Slot(quartz).up * (.85f * EarthElevator.ContainerScale)), .05f,
                "Landed on its plot");
            Assert.AreEqual(3, hud.GetComponentInChildren<OreList>(true).Count, "Ore list shows quartz");
            // Stage: fulfilling the landing contract activates "Tragwerk" (iron).
            foreach (var requirement in freight.Program.Contracts[0].Requirements)
                Deliver(freight, requirement.Material, requirement.CubicMetres);
            yield return null;
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.IronOre));
            Assert.IsTrue(elevator.Slot(freight.Program.IndexOf(MaterialId.IronOre)).gameObject.activeSelf);
            // The inventory shows the newly unlocked ore.
            mining.Inventory.TryAdd(MaterialId.IronOre, Unit);
            mining.OpenMenu(FieldMenu.Inventory);
            yield return null;
            yield return null;
            Assert.GreaterOrEqual(hud.Inventory.ResourceTiles, 2, "Quartz and iron tiles");
            mining.CloseMenu();
        }

        [UnityTest]
        public IEnumerator BuildingTileStartsTheBuildModeAndToolsSwitchWithNumberKeys()
        {
#if UNITY_EDITOR
            bool previousBackground = Application.runInBackground;
            var previousRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            Application.runInBackground = true;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return Load();
                var mining = Object.FindFirstObjectByType<EarthMining>();
                var freight = mining.Elevator.Freight;
                foreach (var requirement in freight.Program.Contracts[0].Requirements)
                    Deliver(freight, requirement.Material, requirement.CubicMetres);
                yield return null;
                yield return null;
                var entries = mining.Equipment.Entries;
                // Fixed hotbar (ENTSCHEIDUNGEN.md #174): the landing contract adds no building tile by itself; the player
                // pins the collector hopper (key 8) and that tile starts its preview like the build panel would.
                foreach (var entry in entries) Assert.AreNotEqual(HotbarKind.Building, entry.Kind, "no automatic building tile");
                if (freight.Credits < 1000) Assert.IsTrue(mining.GetComponent<Core.DeveloperMode>().SetCredits(1000));
                const int beam = 7;
                Assert.IsTrue(mining.PinBuild(beam, "hopper", out string reason), reason);
                Assert.AreEqual(HotbarKind.Pin, entries[beam].Kind, "Pinned hopper tile on key 8");
                int held = mining.Equipment.Slot;
                yield return PressKey(keyboard, Key.Digit1 + beam);
                Assert.AreEqual(BuildChoice.Beam, mining.Planner.Active, "Building tile = build mode with ghost");
                Assert.AreEqual(held, mining.Equipment.Slot, "the pin is used, not held");
                yield return PressKey(keyboard, Key.Digit1);
                Assert.AreEqual(BuildChoice.None, mining.Planner.Active, "Tool tile leaves the build mode");
                Assert.IsTrue(mining.Equipment.HoldsTool);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = previousRouting;
                Application.runInBackground = previousBackground;
#endif
            }
        }

        [UnityTest]
        public IEnumerator GamepadWalksThroughEveryInventoryTab()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return Load();
                var mining = Object.FindFirstObjectByType<EarthMining>();
                mining.Inventory.TryAdd(MaterialId.Soil, 3 * Unit);
                mining.Inventory.TryAdd(MaterialId.Stone, 2 * Unit);
                var inventory = mining.GetComponent<EarthHud>().Inventory;
                yield return Press(pad, GamepadButton.Select);
                Assert.AreEqual(FieldMenu.Inventory, mining.Menu);
                Assert.AreEqual(InventoryTab.Backpack, inventory.Tab);
                Assert.IsNotNull(EventSystem.current.currentSelectedGameObject, "A tile has the focus");
                Assert.AreEqual(2, inventory.ResourceTiles);
                // D-pad right moves the focus to the next tile.
                var before = EventSystem.current.currentSelectedGameObject;
                yield return Press(pad, GamepadButton.DpadRight);
                Assert.AreNotSame(before, EventSystem.current.currentSelectedGameObject, "Focus moves inside the grid");
                var seen = new List<InventoryTab> { inventory.Tab };
                for (int i = 0; i < 4; i++)
                {
                    yield return Press(pad, GamepadButton.RightShoulder);
                    seen.Add(inventory.Tab);
                    Assert.IsNotNull(EventSystem.current.currentSelectedGameObject, $"Focus on tab {inventory.Tab}");
                }
                CollectionAssert.AreEqual(new[] { InventoryTab.Backpack, InventoryTab.Tools, InventoryTab.Upgrades, InventoryTab.Blueprints, InventoryTab.Backpack }, seen);
                yield return Press(pad, GamepadButton.LeftShoulder);
                Assert.AreEqual(InventoryTab.Blueprints, inventory.Tab);
                yield return Press(pad, GamepadButton.East);
                Assert.AreEqual(FieldMenu.Closed, mining.Menu);
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest]
        public IEnumerator VersionSevenSaveLoadsIntoTheNewShipping()
        {
            string path = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".gz");
            try
            {
                yield return Load();
                var mining = Object.FindFirstObjectByType<EarthMining>();
                var freight = mining.Elevator.Freight;
                // A version 7 world: stone in its container, a soil load "flying" (old layout: still in the container),
                // copper in the backpack. Built from real terrain so the balance check of the load applies.
                EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, MaterialId.Stone, 4);
                freight.Load(mining.Inventory, MaterialId.Stone);
                EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, MaterialId.Soil, 6);
                freight.Load(mining.Inventory, MaterialId.Soil);
                freight.Ship(MaterialId.Soil);
                freight.Advance(.6f);
                EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, MaterialId.CopperOre, 1);
                mining.Crew.Save(path);
                Assert.AreEqual(Localization.Text("crew.saved"), mining.Crew.Status);
                var state = Core.ExpeditionSnapshot.Read(path);
                state.version = 7;
                state.freight.loadsByMaterial[(int)MaterialId.Soil] = state.freight.cabinLoad;
                state.freight.cabinLoad = 0;
                state.freight.queue = null;
                state.freight.unlocked = 0;
                state.freight.manualShipping = 0;
                state.freight.arrivals = 0;
                Core.ExpeditionSnapshot.Write(path, state);
                mining.Crew.Load(path);
                Assert.AreEqual(Localization.Text("crew.loaded"), mining.Crew.Status, "Version 7 loads");
                Assert.AreEqual(MaterialId.Soil, freight.Flying);
                Assert.AreEqual(6 * Unit, freight.CabinLoad, "The flying soil became the cabin load");
                Assert.AreEqual(0, freight.Container(MaterialId.Soil).Amount);
                Assert.AreEqual(4 * Unit, freight.Container(MaterialId.Stone).Amount);
                Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.CopperOre), "Copper in the backpack is unlocked");
                Assert.IsTrue(freight.AutoShip(MaterialId.Stone));
                yield return null;
                Assert.IsTrue(mining.Elevator.Slot(freight.Program.IndexOf(MaterialId.CopperOre)).gameObject.activeSelf);
                Assert.IsFalse(mining.Elevator.Landing(MaterialId.CopperOre), "Loading shows containers without the landing");
                yield return new WaitForSeconds(EarthFreight.LegSeconds + .3f);
                Assert.AreEqual(6 * Unit, freight.Delivered(MaterialId.Soil));
            }
            finally
            {
                System.IO.File.Delete(path);
                System.IO.File.Delete(path + ".bak");
            }
        }

        /// <summary>Books a delivery through containers and cabin (volume from a scratch pack, not from the terrain).</summary>
        private static void Deliver(EarthFreight freight, MaterialId material, int cubicMetres)
        {
            var pack = new HarvestInventory(cubicMetres * Unit);
            Assert.IsTrue(pack.TryAdd(material, pack.Capacity));
            while (pack.Amount > 0 || freight.Container(material).Amount > 0 || freight.Flying != MaterialId.None)
            {
                freight.Load(pack, material);
                freight.Ship(material);
                freight.Advance(2 * EarthFreight.LegSeconds);
            }
        }

        private static IEnumerator Press(Gamepad pad, GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }

        private static IEnumerator PressKey(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }
    }
}
