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
    /// Acceptance of the loading bay, sales, the shot, unlocks, hotbar and inventory navigation on the real planet with the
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
        internal static IEnumerator StandAndLook(EarthMining mining, Vector3 local, Vector3 target)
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
        public IEnumerator MixedBackpackIsSortedAtTheHopperAndTheTerminalFiresTheStage()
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
                Assert.AreEqual(8 * Unit, freight.StageLoad(MaterialId.Soil));
                Assert.AreEqual(5 * Unit, freight.StageLoad(MaterialId.Stone));
                long iron = freight.Program.Material(MaterialId.IronOre).CreditsFor(2 * Unit);
                Assert.Greater(iron, 0);
                Assert.AreEqual(2 * Unit, freight.Delivered(MaterialId.IronOre), "The landing stage does not need iron: sold on the spot");
                Assert.AreEqual(iron, freight.Credits, "and paid at once; the containers pay nothing yet");
                Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.IronOre), "Iron was discovered");
                yield return null;
                Assert.Greater(elevator.Stream.Flying, 0, "Material stream from the hopper");

                // The rest of the stage; the two trips of the loader are watched by ElevatorPlayTests.
                CannonDriver.Harvest(mining);
                Assert.AreEqual(MaterialId.Soil, freight.Flying, "The loader fetches the first full container");
                CollectionAssert.AreEqual(new[] { MaterialId.Stone }, freight.Queue);
                freight.Advance(60);
                Assert.AreEqual(FireCheck.Ready, freight.CheckFire());

                // Terminal at the tower foot: E opens the loading screen with the firing button in focus.
                // On the inner walkway at +x, looking at the tower foot.
                yield return StandAndLook(mining, new Vector3(elevator.Rig.TowerFoot + 2.5f, elevator.Rig.DeckHeight, 0),
                    elevator.transform.position + elevator.transform.up * (elevator.Rig.DeckHeight + 1.5f));
                Assert.IsTrue(mining.AtTerminal, "Tower foot is the terminal");
                yield return Press(pad, GamepadButton.North);
                Assert.AreEqual(FieldMenu.Shipping, mining.Menu);
                var menu = mining.GetComponent<ShippingMenu>();
                yield return null;
                Assert.AreEqual(2, menu.RowCount, "One row per requirement of the stage: soil and stone");
                Assert.IsTrue(menu.Fire.interactable, "Ready to fire");
                Assert.AreSame(menu.Fire.gameObject, EventSystem.current.currentSelectedGameObject, "The firing button has the focus");
                yield return Press(pad, GamepadButton.South);
                Assert.IsTrue(freight.ShotFlying, "Fired");
                yield return null;
                Assert.IsFalse(menu.Fire.interactable, "One shot per stage");
                yield return Press(pad, GamepadButton.East);
                Assert.AreEqual(FieldMenu.Closed, mining.Menu);
                Assert.AreEqual(iron, freight.Credits, "The shot pays when it arrives");
                until = Time.time + EarthFreight.FlightSeconds + 1;
                while (Time.time < until && freight.ShotFlying) yield return null;
                Assert.AreEqual(20 * Unit, freight.Delivered(MaterialId.Soil));
                Assert.AreEqual(12 * Unit, freight.Delivered(MaterialId.Stone));
                Assert.AreEqual(1, freight.CompletedContracts);
                Assert.AreEqual(1, freight.Arrivals);
                Assert.AreEqual(1, elevator.Blast.Shots);
                long stage = 20 + 30 + freight.Program.Contracts[0].BonusCredits;
                Assert.AreEqual(stage, freight.LastArrival.credits, "20 m³ soil à 1, 12 m³ stone à 2.5 and the bonus");
                Assert.AreEqual(iron + stage, freight.Credits);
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
        public IEnumerator TheStreamOfASaleEndsAfterItsSamples()
        {
            yield return Load();
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var elevator = mining.Elevator;
            var pack = new HarvestInventory(3 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.IronOre, 3 * Unit));
            Assert.AreEqual(3 * Unit, elevator.Freight.Unload(pack).Sold);
            yield return null;
            yield return null;
            Assert.Greater(elevator.Stream.Flying, 0, "The sale streams to the buyer hatch");
            yield return new WaitForSeconds(CargoStream.FlightSeconds + 2);
            Assert.AreEqual(0, elevator.Stream.Flying, "One sale, one stream");
        }

        [UnityTest]
        public IEnumerator PortPlotsAndLoadingBayLeaveWalkwaysAndThePlayerWalksEverywhere()
        {
            yield return Load();
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var elevator = mining.Elevator;
            var rig = elevator.Rig;
            var root = elevator.transform;
            var freight = elevator.Freight;
            Assert.NotNull(rig, "Model loaded");
            Assert.AreEqual(2, rig.Ramps.Count, "Two ramps");
            Assert.GreaterOrEqual(rig.Slots.Count, 16, "Plots for every material plus reserve");
            Assert.IsTrue(rig.IntakeSlot.HasValue, "Intake hopper plot");
            // Footprint of a port plot (tangential × radial, m).
            var size = new Vector2(2, 1.875f);
            float inner = rig.RingRadius - size.y * .5f, outer = rig.RingRadius + size.y * .5f;
            Assert.GreaterOrEqual(inner - rig.TowerFoot, 3f, "Walkway between tower foot and plots");
            Assert.GreaterOrEqual(elevator.PlatformRadius - .3f - outer, 2.5f, "Walkway between plots and rim");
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
            // Every port plot lies on the deck (not on the ground).
            Assert.AreEqual(freight.Program.Materials.Count, elevator.SlotCount);
            for (int i = 0; i < elevator.SlotCount; i++)
                Assert.AreEqual(rig.DeckHeight, root.InverseTransformPoint(elevator.Slot(i).position).y, .05f, $"Plot {i} on the deck");

            float innerWalk = (rig.TowerFoot + inner) * .5f, outerWalk = (outer + elevator.PlatformRadius - .3f) * .5f;
            // The loading bay: every bay leaves the outer walkway free for the largest container, and the containers of the
            // running stage do not touch each other. Its side of the inner walkway belongs to the loader.
            Vector3 bayCentre = Vector3.zero;
            for (int i = 0; i < elevator.BayCount; i++)
            {
                Vector3 bay = root.InverseTransformPoint(elevator.Bay(i).position);
                bayCentre += new Vector3(bay.x, 0, bay.z);
                float reach = StageCapsule.TemplateDiameter * .5f * StageCapsule.LargestScale;
                Assert.Less(new Vector2(bay.x, bay.z).magnitude + reach, outerWalk - .4f, $"Bay {i} leaves the outer walkway");
            }
            float loading = Mathf.Atan2(bayCentre.x, bayCentre.z) * Mathf.Rad2Deg;
            bool AtLoader(float angle) => Mathf.Abs(Mathf.DeltaAngle(angle, loading)) < 75;
            var soil = elevator.Capsule(MaterialId.Soil);
            var stone = elevator.Capsule(MaterialId.Stone);
            Assert.Greater(Vector3.Distance(soil.transform.position, stone.transform.position), soil.Radius + stone.Radius + .5f, "Containers stand apart");
            foreach (var ramp in rig.Ramps) Assert.IsFalse(AtLoader(ramp.Yaw), $"{ramp.Prefix} ends beside the loading bay");
            // Headroom: nothing lower than 2.6 m above the walkways.
            for (float a = 0; a < 360; a += 5)
                foreach (float r in new[] { innerWalk, outerWalk })
                {
                    if (r == innerWalk && AtLoader(a)) continue;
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
            // Up the main ramp, once along the rim, around the tower up to the loading bay on both sides, between two
            // neighbouring plots, down the rear ramp.
            var route = new List<Vector3>();
            for (float t = 0; t <= 1.001f; t += .2f) route.Add(RampPoint(main, t));
            for (float a = 0; a <= 360; a += 8) route.Add(Quaternion.Euler(0, a, 0) * Vector3.forward * outerWalk);
            // Away from the loader first, then as far as it allows, and back to the rear ramp.
            float turn = -Mathf.Sign(Mathf.DeltaAngle(main.Yaw, loading));
            var inside = new List<Vector3>();
            for (float a = 0; a < 360 && !AtLoader(main.Yaw + a * turn); a += 12)
                inside.Add(Quaternion.Euler(0, main.Yaw + a * turn, 0) * Vector3.forward * innerWalk);
            Assert.Greater(inside.Count, 15, "Half the tower and more can be walked around inside");
            route.AddRange(inside);
            for (int i = inside.Count - 1; i >= 0 && Vector3.Angle(inside[i], Quaternion.Euler(0, rear.Yaw, 0) * Vector3.forward) > 7; i--)
                route.Add(inside[i]);
            route.Add(Quaternion.Euler(0, rear.Yaw, 0) * Vector3.forward * innerWalk);
            route.Add(Quaternion.Euler(0, rear.Yaw, 0) * Vector3.forward * outerWalk);
            // Two neighbouring plots beside the rear ramp, on the side away from the loader.
            float beside = rear.Yaw - Mathf.Sign(Mathf.DeltaAngle(rear.Yaw, loading)) * 35;
            var first = rig.Slots[0];
            foreach (var plot in rig.Slots)
                if (Mathf.Abs(Mathf.DeltaAngle(plot.Angle, beside)) < Mathf.Abs(Mathf.DeltaAngle(first.Angle, beside))) first = plot;
            Logistics.DeckSlot neighbour = rig.Slots[first.Index == rig.Slots[0].Index ? 1 : 0];
            foreach (var plot in rig.Slots)
                if (plot.Index != first.Index && Mathf.Abs(Mathf.DeltaAngle(plot.Angle, first.Angle)) <
                    Mathf.Abs(Mathf.DeltaAngle(neighbour.Angle, first.Angle))) neighbour = plot;
            float gapAngle = first.Angle + Mathf.DeltaAngle(first.Angle, neighbour.Angle) * .5f;
            float toGap = Mathf.DeltaAngle(rear.Yaw, gapAngle);
            for (float a = 8; a < Mathf.Abs(toGap); a += 8) route.Add(Quaternion.Euler(0, rear.Yaw + a * Mathf.Sign(toGap), 0) * Vector3.forward * outerWalk);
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
        public IEnumerator NewGameShowsTheStageCapsulesAndTheShotBringsTheNextOnes()
        {
            yield return Load();
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var elevator = mining.Elevator;
            var freight = elevator.Freight;
            var hud = mining.GetComponent<EarthHud>();
            ElevatorPlayTests.AssertStageStandsInTheBays(elevator);
            Assert.AreEqual(20 * Unit, freight.StageCapacity(MaterialId.Soil), "As large as the requirement");
            Assert.AreEqual(12 * Unit, freight.StageCapacity(MaterialId.Stone));
            Assert.AreEqual(2, hud.GetComponentInChildren<OreList>(true).Count, "Ore list: soil and stone");
            // Discovery: mining quartz long before its contract unlocks it, but the stage gets no container for it.
            EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, MaterialId.Quartz, 1);
            yield return null;
            yield return null;
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Quartz));
            Assert.AreEqual(3, hud.GetComponentInChildren<OreList>(true).Count, "Ore list shows quartz");
            ElevatorPlayTests.AssertStageStandsInTheBays(elevator);
            // Stage: the shot of the landing contract activates "Tragwerk" (iron and stone).
            Assert.IsFalse(freight.Unlocks.IsUnlocked(MaterialId.IronOre));
            CannonDriver.Fill(freight);
            CannonDriver.Settle(freight);
            Assert.AreEqual(1, freight.CompletedContracts);
            yield return null;
            yield return null;
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.IronOre));
            ElevatorPlayTests.AssertStageStandsInTheBays(elevator);
            Assert.IsNotNull(elevator.Capsule(MaterialId.IronOre));
            Assert.IsNull(elevator.Capsule(MaterialId.Soil));
            Assert.AreEqual(0, freight.StageLoad(MaterialId.Stone), "Nothing carries over into the next stage");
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
                CannonDriver.Fill(freight);
                CannonDriver.Settle(freight);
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
        public IEnumerator VersionSevenSaveLoadsIntoTheCannon()
        {
            string path = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".gz");
            try
            {
                yield return Load();
                var mining = Object.FindFirstObjectByType<EarthMining>();
                var elevator = mining.Elevator;
                var freight = elevator.Freight;
                // A version 7 world: stone in its container, a soil load "flying" (old layout: still in the container),
                // copper in the backpack. Built from real terrain so the balance check of the load applies.
                CannonDriver.Sell(mining, MaterialId.Stone, 4);
                CannonDriver.Sell(mining, MaterialId.Soil, 6);
                EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, MaterialId.CopperOre, 1);
                mining.Crew.Save(path);
                Assert.AreEqual(Localization.Text("crew.saved"), mining.Crew.Status);
                var state = Core.ExpeditionSnapshot.Read(path);
                state.version = 7;
                state.freight.flying = MaterialId.Soil;
                state.freight.progress = .2f;
                state.freight.queue = null;
                state.freight.unlocked = 0;
                state.freight.chamberByMaterial = state.freight.advanceByMaterial = state.freight.unpaidByMaterial = null;
                Core.ExpeditionSnapshot.Write(path, state);
                mining.Crew.Load(path);
                Assert.AreEqual(Localization.Text("crew.loaded"), mining.Crew.Status, "Version 7 loads");
                Assert.AreEqual(MaterialId.None, freight.Flying, "The loader rests: the soil is not enough for its container");
                Assert.AreEqual(6 * Unit, freight.StageLoad(MaterialId.Soil), "The flying soil stands in the container of the stage");
                Assert.AreEqual(4 * Unit, freight.StageLoad(MaterialId.Stone));
                Assert.AreEqual(0, freight.TotalDelivered);
                Assert.AreEqual(0, freight.Credits);
                Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.CopperOre), "Copper in the backpack is unlocked");
                yield return null;
                yield return null;
                ElevatorPlayTests.AssertStageStandsInTheBays(elevator);
                // The campaign goes on from there, and the balance still holds.
                CannonDriver.CompleteStage(mining);
                Assert.AreEqual(20 * Unit, freight.Delivered(MaterialId.Soil));
                Assert.AreEqual(12 * Unit, freight.Delivered(MaterialId.Stone));
                mining.Crew.Save(path);
                Assert.AreEqual(Localization.Text("crew.saved"), mining.Crew.Status);
            }
            finally
            {
                System.IO.File.Delete(path);
                System.IO.File.Delete(path + ".bak");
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
