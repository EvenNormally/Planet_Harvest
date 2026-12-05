using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Fixed hotbar in the running game (ENTSCHEIDUNGEN.md #174): key 7 is the build plan, V opens it on foot whatever is
    /// in hand, RMB closes it, pins are personal and saved, L calls the drift collector.
    /// </summary>
    public class HotbarPlayTests
    {
        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        [UnityTest]
        public IEnumerator Hot01_AFreshGameHasTheBuildPlanOnKeySevenAndNoBuildingTile()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var entries = game.Miner.Equipment.Entries;
            Assert.AreEqual(Hotbar.MaxSlots, entries.Count, "ten fixed slots");
            Assert.AreEqual(HotbarKind.Tool, entries[0].Kind, "key 1: the hand drill");
            Assert.AreEqual(HotbarKind.BuildTool, entries[Hotbar.BuildPlanSlot].Kind, "key 7: the build plan");
            foreach (var entry in entries)
            {
                Assert.AreNotEqual(HotbarKind.Building, entry.Kind, "no automatic building tile");
                Assert.AreNotEqual(HotbarKind.Pin, entry.Kind, "no pins in a fresh game");
            }
            Assert.IsTrue(game.Miner.Equipment.HoldsTool);
        }

        [UnityTest]
        public IEnumerator Hot02_VOpensTheBuildPlanWithAToolInHandAndRightClickClosesIt()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(miner.Equipment.HoldsTool, "the drill is in hand");
            int held = miner.Equipment.Slot;
            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
            Assert.AreEqual(FieldMenu.Build, miner.Menu);
            Assert.AreEqual(BuildChoice.None, miner.Planner.Active, "opening the plan starts no preview");
            Assert.AreEqual(held, miner.Equipment.Slot, "the held tool stays selected");
            yield return game.PressMouse(MouseButton.Right);
            Assert.IsNull(GameDriver.Find("Baupanel"), "RMB closes the build plan");
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);
            Assert.IsTrue(miner.Equipment.HoldsTool, "the drill is still in hand");
            Assert.AreEqual(held, miner.Equipment.Slot);
            // V opens it again after the close (the close did not swallow the next press).
            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
            yield return game.Press(Key.V);
            Assert.IsNull(GameDriver.Find("Baupanel"), "V closes the build plan again");
        }

        [UnityTest]
        public IEnumerator Hot03_KeySevenOpensTheBuildPlanAndNeverBecomesTheHeldTool()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            int held = miner.Equipment.Slot;
            yield return game.Press(Key.Digit7);
            GameDriver.Require("Baupanel");
            Assert.AreEqual(FieldMenu.Build, miner.Menu);
            Assert.AreEqual(BuildChoice.None, miner.Planner.Active, "no preview without a choice");
            Assert.AreEqual(held, miner.Equipment.Slot, "the build plan is used, not held");
            yield return game.Press(Key.Escape);
            Assert.IsNull(GameDriver.Find("Baupanel"), "Esc closes");
            Assert.IsTrue(miner.Equipment.HoldsTool, "after closing the previous tool is in hand");
            // An empty slot does nothing.
            Assert.AreEqual(HotbarKind.Empty, miner.Equipment.Entries[4].Kind, "key 5 is empty in a fresh game");
            yield return game.Press(Key.Digit5);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);
            Assert.AreEqual(held, miner.Equipment.Slot, "an empty slot is never selected");
            Assert.IsTrue(miner.Equipment.HoldsTool);
        }

        [UnityTest]
        public IEnumerator Hot04_APinOnKeyNineSurvivesSaveAndLoadAndUnpinRemovesIt()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            const int slot = 8; // key 9
            Assert.IsFalse(miner.PinBuild(Hotbar.BuildPlanSlot, "workshop", out string reason), "key 7 belongs to the build plan");
            Assert.AreEqual("hotbar.slotReserved", reason);
            Assert.IsFalse(miner.PinBuild(0, "workshop", out reason), "a tool sits on key 1");
            Assert.AreEqual("hotbar.slotTool", reason);
            Assert.IsFalse(miner.PinBuild(slot, "no-such-entry", out reason));
            Assert.AreEqual("hotbar.notPinnable", reason);
            Assert.IsTrue(miner.PinBuild(slot, "workshop", out reason), reason);
            yield return null;
            Assert.AreEqual("workshop", miner.Pins.Get(slot));
            Assert.AreEqual(HotbarKind.Pin, miner.Equipment.Entries[slot].Kind);
            Assert.AreEqual("workshop", miner.Equipment.Entries[slot].Pin);
            Assert.AreEqual(HotbarKind.BuildTool, miner.Equipment.Entries[Hotbar.BuildPlanSlot].Kind, "the build plan stays");

            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status, "the save succeeds");
                // Remove the pin after saving: the load must bring it back from the save.
                Assert.IsTrue(miner.UnpinBuild(slot));
                yield return null;
                Assert.IsNull(miner.Pins.Get(slot), "unpin removes the pin");
                Assert.AreEqual(HotbarKind.Empty, miner.Equipment.Entries[slot].Kind, "the slot is empty again");
                Assert.IsFalse(miner.UnpinBuild(slot), "nothing left to remove");
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status, "the save loads");
                yield return null;
                Assert.AreEqual("workshop", miner.Pins.Get(slot), "the pin comes back from the save");
                Assert.AreEqual(HotbarKind.Pin, miner.Equipment.Entries[slot].Kind);
                Assert.AreEqual(HotbarKind.BuildTool, miner.Equipment.Entries[Hotbar.BuildPlanSlot].Kind);
                Assert.IsTrue(miner.UnpinBuild(slot));
                yield return null;
                Assert.AreEqual(HotbarKind.Empty, miner.Equipment.Entries[slot].Kind, "unpin after the load");
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        [UnityTest]
        public IEnumerator Hot05_AConstructionPinNamesItsLockAndStartsThePartPreviewOnceUnlocked()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            const int slot = 7; // key 8
            var floor = PlanetHarvest.Construction.ConstructionCatalog.Get(PlanetHarvest.Construction.ModuleKind.Floor);
            Assert.IsTrue(miner.PinBuild(slot, "floor", out string reason), reason);
            yield return null;
            int held = miner.Equipment.Slot;

            // Fresh expedition: the kit unlocks with the first contract; the pin says so and starts nothing.
            Assert.Less(miner.Elevator.Freight.CompletedContracts, floor.UnlockContracts, "the kit is still locked");
            yield return game.Press(Key.Digit8);
            Assert.AreEqual(BuildChoice.None, miner.Planner.Active, "a locked part starts no preview");
            Assert.AreEqual(UI.Localization.Format("place.lockedAfter", floor.UnlockContracts), miner.BuildMessage);
            Assert.AreEqual(held, miner.Equipment.Slot, "a pin is used, not held");

            // Unlocked and affordable: the same key starts the part preview; the hand tool stays selected.
            var developer = miner.GetComponent<PlanetHarvest.Core.DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("mid"));
            Assert.IsTrue(developer.SetCredits(1000));
            yield return null;
            Assert.AreEqual("floor", miner.Pins.Get(slot), "the preset keeps the pin");
            held = miner.Equipment.Slot;
            long credits = miner.Elevator.Freight.Credits;
            yield return game.Press(Key.Digit8);
            Assert.AreEqual(BuildChoice.Module, miner.Planner.Active, "the pin starts the part preview");
            Assert.AreEqual(PlanetHarvest.Construction.ModuleKind.Floor, miner.Planner.ModulePart);
            Assert.AreEqual(held, miner.Equipment.Slot, "a pin is used, not held");
            Assert.AreEqual(credits, miner.Elevator.Freight.Credits, "starting a preview books nothing");
            miner.Planner.Cancel();
        }

        [UnityTest]
        public IEnumerator Hot06_LCallsTheDriftCollector()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            miner.Notify(string.Empty);
            yield return game.Press(Key.L);
            // A fresh campaign owns no drift collector: the call is made and answered with "none" (the flight itself is
            // covered by AlienVehiclePlayTests).
            Assert.That(miner.BuildMessage, Is.EqualTo(UI.Localization.Text("vehicle.callNone"))
                .Or.EqualTo(UI.Localization.Text("vehicle.called")), "L reaches the collector call");
            Assert.AreEqual(FieldMenu.Closed, miner.Menu, "L opens nothing");
            Assert.AreEqual(BuildChoice.None, miner.Planner.Active);
        }
    }
}
