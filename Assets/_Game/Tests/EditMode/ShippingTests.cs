using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Intake sorting, terminal shipping, cabin queue, auto shipping, unlocks, save v7 → v8, hotbar and yard ring.</summary>
    public class ShippingTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static HarvestInventory Pack(params (MaterialId material, int cubicMetres)[] contents)
        {
            var pack = new HarvestInventory(100 * Unit);
            foreach (var (material, amount) in contents) Assert.IsTrue(pack.TryAdd(material, amount * Unit));
            return pack;
        }

        [Test]
        public void UnloadSortsAMixedBackpackIntoItsContainersAndKeepsWhatDoesNotFit()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            freight.SetAutoShip(MaterialId.Stone, false);
            var pack = Pack((MaterialId.Soil, 5), (MaterialId.Stone, 15), (MaterialId.IronOre, 2), (MaterialId.Regolith, 1));
            var result = freight.Unload(pack);
            Assert.AreEqual(5 * Unit, freight.Container(MaterialId.Soil).Amount);
            Assert.AreEqual(12 * Unit, freight.Container(MaterialId.Stone).Amount, "Stone container holds 12 m³.");
            Assert.AreEqual(2 * Unit, freight.Container(MaterialId.IronOre).Amount);
            Assert.AreEqual(19 * Unit, result.Moved);
            Assert.AreEqual(3 * Unit, result.Left);
            Assert.AreEqual(MaterialId.Stone, result.Full);
            Assert.AreEqual(3 * Unit, pack.AmountOf(MaterialId.Stone), "The rest stays in the backpack.");
            Assert.AreEqual(Unit, pack.AmountOf(MaterialId.Regolith), "Not deliverable: untouched.");
            Assert.AreEqual(MaterialId.None, freight.Flying, "Auto shipping off: the full stone container waits.");
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.IronOre), "Iron in the backpack was discovered.");
        }

        [Test]
        public void FullContainerShipsItselfOnlyWithAutoShipping()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.IsTrue(freight.AutoShip(MaterialId.Soil), "Default: auto shipping on.");
            freight.Unload(Pack((MaterialId.Soil, 20)));
            Assert.AreEqual(MaterialId.Soil, freight.Flying);
            Assert.AreEqual(20 * Unit, freight.CabinLoad);
            Assert.AreEqual(0, freight.Container(MaterialId.Soil).Amount);

            var manual = new EarthFreight(TestFreight.Act1());
            manual.SetAutoShip(MaterialId.Soil, false);
            manual.Unload(Pack((MaterialId.Soil, 20)));
            Assert.AreEqual(MaterialId.None, manual.Flying);
            manual.SetAutoShip(MaterialId.Soil, true);
            Assert.AreEqual(MaterialId.Soil, manual.Flying, "Switching auto shipping on sends a full container at once.");
        }

        [Test]
        public void PartialShipmentNeedsOneCubicMetreAndPaysOnArrival()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new HarvestInventory(10 * Unit);
            pack.TryAdd(MaterialId.Stone, Unit / 2);
            freight.Unload(pack);
            Assert.IsFalse(freight.Ship(MaterialId.Stone), "Half a cubic metre is not worth a trip.");
            pack.TryAdd(MaterialId.Stone, 3 * Unit);
            freight.Unload(pack);
            Assert.IsTrue(freight.Ship(MaterialId.Stone));
            Assert.IsFalse(freight.Ship(MaterialId.Stone), "Container is empty after departure.");
            Assert.AreEqual(0, freight.Credits);
            freight.Advance(EarthFreight.LegSeconds);
            Assert.AreEqual(1, freight.Arrivals);
            Assert.AreEqual((MaterialId.Stone, 3 * Unit + Unit / 2, 8L), freight.LastArrival);
            Assert.AreEqual(8, freight.Credits);
            Assert.AreEqual(3 * Unit + Unit / 2, freight.Delivered(MaterialId.Stone));
        }

        [Test]
        public void QueueRunsTripsInOrderWithOneLoadPerTrip()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            freight.Unload(Pack((MaterialId.Soil, 4), (MaterialId.Stone, 3), (MaterialId.IronOre, 2)));
            Assert.IsTrue(freight.Ship(MaterialId.Stone));
            Assert.IsTrue(freight.Ship(MaterialId.Soil));
            Assert.IsTrue(freight.Ship(MaterialId.IronOre));
            Assert.AreEqual(MaterialId.Stone, freight.Flying);
            CollectionAssert.AreEqual(new[] { MaterialId.Soil, MaterialId.IronOre }, freight.Queue);
            Assert.IsFalse(freight.Ship(MaterialId.Soil), "Already queued.");
            Assert.AreEqual(2 * EarthFreight.LegSeconds, freight.TripRemaining, 1e-4f);
            freight.Advance(2 * EarthFreight.LegSeconds);
            Assert.AreEqual(MaterialId.Soil, freight.Flying);
            CollectionAssert.AreEqual(new[] { MaterialId.IronOre }, freight.Queue);
            freight.Advance(4 * EarthFreight.LegSeconds);
            Assert.AreEqual(MaterialId.None, freight.Flying);
            Assert.AreEqual(3, freight.Arrivals);
            Assert.AreEqual(9 * Unit, freight.TotalDelivered);
        }

        [Test]
        public void ContractShippingSendsOnlyWhatTheContractStillNeeds()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            freight.Unload(Pack((MaterialId.Soil, 6), (MaterialId.Stone, 4), (MaterialId.IronOre, 3)));
            Assert.AreEqual(2, freight.ShipContract(), "Landing contract: soil and stone, not iron.");
            Assert.AreEqual(MaterialId.Soil, freight.Flying);
            CollectionAssert.AreEqual(new[] { MaterialId.Stone }, freight.Queue);
            Assert.AreEqual(3 * Unit, freight.Container(MaterialId.IronOre).Amount);
            Assert.AreEqual(14 * Unit, freight.NeededForContract(MaterialId.Soil), "20 needed, 6 in the cabin.");
            freight.Advance(20);
            Assert.AreEqual(0, freight.ShipContract(), "Nothing left in the needed containers.");
        }

        [Test]
        public void NoDoubleBookingAcrossUnloadShipAndArrival()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 23), (MaterialId.Stone, 12));
            long total = pack.Amount;
            freight.Unload(pack);
            freight.Unload(pack);
            freight.ShipContract();
            for (int i = 0; i < 20; i++)
            {
                long booked = pack.Amount + freight.AtDock + freight.InFlight + freight.TotalDelivered;
                Assert.AreEqual(total, booked, $"Balance step {i}");
                freight.Advance(.7f);
                freight.Unload(pack);
                freight.ShipContract();
            }
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(total, freight.TotalDelivered + freight.AtDock + freight.InFlight + pack.Amount);
        }

        [Test]
        public void UnlockStagesFollowTheContractsAndDiscovery()
        {
            var program = TestFreight.Act1();
            var freight = new EarthFreight(program);
            Assert.AreEqual(0, MaterialUnlocks.Stage(program, MaterialId.Soil));
            Assert.AreEqual(1, MaterialUnlocks.Stage(program, MaterialId.IronOre));
            Assert.AreEqual(3, MaterialUnlocks.Stage(program, MaterialId.Quartz));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Soil));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Stone));
            Assert.IsFalse(freight.Unlocks.IsUnlocked(MaterialId.IronOre));
            Assert.AreEqual(2, freight.Unlocks.Count);
            // Stage: fulfilling the landing contract activates "Tragwerk", which asks for iron.
            TestFreight.Deliver(freight, MaterialId.Soil, 20);
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.IronOre));
            Assert.AreEqual(MaterialId.IronOre, freight.Unlocks.Latest);
            Assert.IsFalse(freight.Unlocks.IsUnlocked(MaterialId.CopperOre));
            // Discovery: quartz mined early gets its container at once.
            var pack = Pack((MaterialId.Quartz, 1));
            Assert.AreEqual(1, freight.Unlocks.Discover(pack));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Quartz));
            Assert.IsFalse(freight.Unlocks.IsUnlocked(MaterialId.CopperOre));
            Assert.Throws<System.ArgumentException>(() => freight.Unlocks.Restore(1 << (int)MaterialId.Gold), "Not in the program.");
        }

        [Test]
        public void VersionSevenSaveMigratesCabinQueueAndUnlocks()
        {
            var program = TestFreight.Act1();
            var state = new ExpeditionSnapshot
            {
                version = 7,
                host = new MinerSnapshot { amounts = new long[HarvestInventory.MaterialSlots] },
                guest = new MinerSnapshot { amounts = new long[HarvestInventory.MaterialSlots] },
                freight = new FreightSnapshot
                {
                    deliveredByMaterial = new long[HarvestInventory.MaterialSlots], loadsByMaterial = new long[HarvestInventory.MaterialSlots],
                    flying = MaterialId.Stone, returning = false, progress = .4f, credits = 5
                }
            };
            state.freight.loadsByMaterial[(int)MaterialId.Stone] = 12 * Unit;
            state.freight.loadsByMaterial[(int)MaterialId.Soil] = 3 * Unit;
            state.guest.amounts[(int)MaterialId.CopperOre] = Unit;
            state.Upgrade(program);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(12 * Unit, state.freight.cabinLoad, "The flying container load moves into the cabin.");
            Assert.AreEqual(0, state.freight.loadsByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(3 * Unit, state.freight.loadsByMaterial[(int)MaterialId.Soil]);
            Assert.IsEmpty(state.freight.queue);
            Assert.AreEqual(0, state.freight.manualShipping, "Auto shipping on everywhere.");
            var freight = new EarthFreight(program);
            freight.Restore(state.freight);
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Soil));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Stone));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.CopperOre), "In a backpack: unlocked.");
            Assert.IsFalse(freight.Unlocks.IsUnlocked(MaterialId.Quartz));
            Assert.IsTrue(freight.AutoShip(MaterialId.Stone));
            freight.Advance(EarthFreight.LegSeconds);
            Assert.AreEqual(12 * Unit, freight.Delivered(MaterialId.Stone), "The migrated cabin load arrives once.");
            Assert.AreEqual(5 + 30, freight.Credits);
            // Round trip of the new fields.
            freight.SetAutoShip(MaterialId.Soil, false);
            freight.Ship(MaterialId.Soil);
            var copy = new EarthFreight(program);
            copy.Restore(JsonUtility.FromJson<FreightSnapshot>(JsonUtility.ToJson(freight.Capture())));
            Assert.IsFalse(copy.AutoShip(MaterialId.Soil));
            CollectionAssert.AreEqual(freight.Queue, copy.Queue);
            Assert.AreEqual(freight.Unlocks.Mask, copy.Unlocks.Mask);
            Assert.AreEqual(freight.Arrivals, copy.Arrivals);
        }

        [Test]
        public void HotbarHoldsToolsScannerAndBuildingsButNeverMaterials()
        {
            // Fixed slots (ENTSCHEIDUNGEN.md #174): buildings appear only as the player's own pins, never by themselves.
            var tools = new MiningTools();
            var entries = new List<HotbarEntry>();
            foreach (bool scanner in new[] { false, true })
            foreach (bool pinned in new[] { false, true })
            for (int owned = 1; owned <= MiningTools.AllOwned; owned += 2)
            {
                tools.Restore(owned, MiningTool.Pick);
                var pins = new HotbarPins();
                if (pinned)
                {
                    Assert.IsTrue(pins.TrySet(8, "hopper", tools, out string reason), reason);
                    Assert.IsTrue(pins.TrySet(9, "robot", tools, out reason), reason);
                }
                Hotbar.ComposeFixed(tools, null, scanner, pins, entries);
                Assert.AreEqual(Hotbar.MaxSlots, entries.Count, "Always ten fixed slots.");
                Assert.AreEqual(HotbarKind.Tool, entries[0].Kind, "Slot 1 is always the starting tool.");
                int pinTiles = 0, buildPlans = 0;
                foreach (var entry in entries)
                {
                    Assert.IsTrue(entry.Kind == HotbarKind.Tool || entry.Kind == HotbarKind.Scanner || entry.Kind == HotbarKind.Pin
                        || entry.Kind == HotbarKind.BuildTool || entry.Kind == HotbarKind.Empty, entry.Kind.ToString());
                    if (entry.Kind == HotbarKind.BuildTool) buildPlans++;
                    if (entry.Kind == HotbarKind.Tool) Assert.IsTrue(tools.Owns(entry.Tool));
                    if (entry.Kind == HotbarKind.Pin) pinTiles++;
                }
                Assert.AreEqual(pinned ? 2 : 0, pinTiles, "Buildings get a tile only as a pin.");
                Assert.AreEqual(1, buildPlans, "Every campaign carries the build plan (ENTSCHEIDUNGEN.md #87, #174).");
                Assert.AreEqual(HotbarKind.BuildTool, entries[Hotbar.BuildPlanSlot].Kind, "The build plan is always key 7.");
            }
            tools.Restore(MiningTools.AllOwned, MiningTool.Drill);
            var full = new HotbarPins();
            Assert.IsTrue(full.TrySet(8, "hopper", tools, out string refused), refused);
            Assert.IsTrue(full.TrySet(9, "robot", tools, out refused), refused);
            Hotbar.ComposeFixed(tools, null, true, full, entries);
            Assert.AreEqual(10, entries.Count, "6 tools, build plan, scanner, 2 pins");
            foreach (var entry in entries) Assert.AreNotEqual(HotbarKind.Empty, entry.Kind, "a full bar has no gap");
            Assert.AreEqual(HotbarKind.Scanner, entries[7].Kind);
            Assert.AreEqual("robot", entries[9].Pin);
        }

        [Test]
        public void OnlyHandTilesAreEverHeld()
        {
            // ENTSCHEIDUNGEN.md #174: the build plan and pins are actions, empty slots nothing; only these go into the hand.
            Assert.IsTrue(FieldEquipment.Holdable(HotbarKind.Tool));
            Assert.IsTrue(FieldEquipment.Holdable(HotbarKind.Scanner));
            Assert.IsTrue(FieldEquipment.Holdable(HotbarKind.Consumable));
            Assert.IsFalse(FieldEquipment.Holdable(HotbarKind.BuildTool));
            Assert.IsFalse(FieldEquipment.Holdable(HotbarKind.Pin));
            Assert.IsFalse(FieldEquipment.Holdable(HotbarKind.Empty));
            Assert.IsFalse(FieldEquipment.Holdable(HotbarKind.Building));
        }

        [Test]
        public void TheInputAssetCarriesTheBuildPlanAndCollectorActions()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(
                "Assets/InputSystem_Actions.inputactions");
            Assert.IsNotNull(asset, "input asset");
            var open = asset.FindAction("Player/" + BuildInput.OpenPanelAction, false);
            var call = asset.FindAction("Player/" + BuildInput.CallCollectorAction, false);
            Assert.IsNotNull(open, "Player/OpenBuildPanel");
            Assert.IsNotNull(call, "Player/CallCollector");
            CollectionAssert.AreEquivalent(new[] { "<Keyboard>/v", "<Gamepad>/dpad/up" }, Paths(open));
            CollectionAssert.AreEquivalent(new[] { "<Keyboard>/l", "<Gamepad>/dpad/down" }, Paths(call));
            foreach (var binding in open.bindings)
                Assert.AreEqual(binding.path.StartsWith("<Gamepad>") ? "Gamepad" : "Keyboard&Mouse", binding.groups, binding.path);
            foreach (var binding in call.bindings)
                Assert.AreEqual(binding.path.StartsWith("<Gamepad>") ? "Gamepad" : "Keyboard&Mouse", binding.groups, binding.path);
            // The asset has both: no field actions are created in code.
            var input = new BuildInput(asset);
            try { Assert.IsNull(input.CreatedFieldMap, "asset actions are used"); }
            finally { input.Dispose(); }
        }

        [Test]
        public void BuildInputCreatesMissingFieldActionsForAnOlderAsset()
        {
            var empty = ScriptableObject.CreateInstance<UnityEngine.InputSystem.InputActionAsset>();
            var partial = ScriptableObject.CreateInstance<UnityEngine.InputSystem.InputActionAsset>();
            // Setup extensions called statically: this file does not import UnityEngine.InputSystem.
            var player = UnityEngine.InputSystem.InputActionSetupExtensions.AddActionMap(partial, "Player");
            var action = UnityEngine.InputSystem.InputActionSetupExtensions.AddAction(player, BuildInput.OpenPanelAction,
                UnityEngine.InputSystem.InputActionType.Button);
            UnityEngine.InputSystem.InputActionSetupExtensions.AddBinding(action, "<Keyboard>/v");
            BuildInput none = null, half = null;
            try
            {
                none = new BuildInput(empty);
                Assert.IsNotNull(none.CreatedMap, "no Build map: created in code");
                Assert.IsNotNull(none.CreatedFieldMap, "no field actions: created in code");
                Assert.AreEqual("Player", none.CreatedFieldMap.name, "same map name, so key hints resolve Player/…");
                CollectionAssert.AreEquivalent(new[] { "<Keyboard>/v", "<Gamepad>/dpad/up" },
                    Paths(none.CreatedFieldMap.FindAction(BuildInput.OpenPanelAction, true)));
                CollectionAssert.AreEquivalent(new[] { "<Keyboard>/l", "<Gamepad>/dpad/down" },
                    Paths(none.CreatedFieldMap.FindAction(BuildInput.CallCollectorAction, true)));
                Assert.IsTrue(none.CreatedFieldMap.enabled, "the field actions are live outside the build mode");
                Assert.IsFalse(none.Enabled, "the build map stays off until building");

                half = new BuildInput(partial);
                Assert.IsNotNull(half.CreatedFieldMap);
                Assert.IsNull(half.CreatedFieldMap.FindAction(BuildInput.OpenPanelAction, false), "an asset action is never shadowed");
                Assert.IsNotNull(half.CreatedFieldMap.FindAction(BuildInput.CallCollectorAction, false));
                Assert.IsFalse(half.OpenPanel, "nothing pressed");
                Assert.IsFalse(half.CallCollector, "nothing pressed");
            }
            finally
            {
                none?.Dispose();
                half?.Dispose();
                Object.DestroyImmediate(empty);
                Object.DestroyImmediate(partial);
            }
        }

        private static List<string> Paths(UnityEngine.InputSystem.InputAction action)
        {
            var paths = new List<string>();
            foreach (var binding in action.bindings) paths.Add(binding.path);
            return paths;
        }

        [Test]
        public void FallbackDeckPlotsKeepGapsAndRampOpenings()
        {
            const float radius = 13.6f;
            var plots = EarthElevator.FallbackPlots(16, radius, 3);
            Assert.AreEqual(16, plots.Count);
            var size = EarthElevator.ContainerSize;
            float inner = radius - size.y / 2;
            for (int i = 0; i < plots.Count; i++)
            {
                Assert.AreEqual(i + 1, plots[i].Index);
                Assert.AreEqual(3, plots[i].Local.y, 1e-4f, "Plots lie on the deck.");
                Assert.AreEqual(radius, new Vector2(plots[i].Local.x, plots[i].Local.z).magnitude, 1e-3f);
                // Both ramp entrances (0 and 180 degrees) stay free.
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(plots[i].Angle, 0)), 24, $"Plot {i} blocks the main ramp");
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(plots[i].Angle, 180)), 24, $"Plot {i} blocks the rear ramp");
                for (int j = 0; j < i; j++)
                {
                    float centre = Vector3.Distance(plots[i].Local, plots[j].Local);
                    Assert.GreaterOrEqual(centre * inner / radius - size.x, 1.5f - 1e-2f, $"Gap {i}/{j}");
                }
            }
            Assert.Less(Mathf.Abs(plots[0].Angle), Mathf.Abs(plots[15].Angle), "The first reserved plots are next to the main ramp.");
            // Deterministic: host and guest compute the same plots.
            var again = EarthElevator.FallbackPlots(16, radius, 3);
            for (int i = 0; i < plots.Count; i++) Assert.AreEqual(plots[i].Angle, again[i].Angle);
        }
    }
}
