using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;

namespace PlanetHarvest.Tests
{
    /// <summary>Fixed hotbar slots and the player's build shortcuts (ENTSCHEIDUNGEN.md #174).</summary>
    public class HotbarPinTests
    {
        private static List<HotbarEntry> Compose(MiningTools tools, Consumables stock, bool scanner, HotbarPins pins)
        {
            var entries = new List<HotbarEntry>();
            Hotbar.ComposeFixed(tools, stock, scanner, pins, entries);
            return entries;
        }

        private static MiningTools AllTools()
        {
            var tools = new MiningTools();
            tools.Restore(MiningTools.AllOwned, MiningTool.Drill);
            return tools;
        }

        [Test]
        public void ANewGameHasTheBuildPlanOnSlotSevenAndNoBuildingTiles()
        {
            var entries = Compose(new MiningTools(), new Consumables(), false, new HotbarPins());
            Assert.AreEqual(Hotbar.MaxSlots, entries.Count, "The bar always has ten slots.");
            Assert.AreEqual(HotbarKind.Tool, entries[0].Kind);
            Assert.AreEqual(MiningTool.Pick, entries[0].Tool);
            Assert.AreEqual(HotbarKind.BuildTool, entries[Hotbar.BuildPlanSlot].Kind, "Key 7 is the build plan from the start.");
            for (int i = 1; i < Hotbar.MaxSlots; i++)
                if (i != Hotbar.BuildPlanSlot) Assert.AreEqual(HotbarKind.Empty, entries[i].Kind, "slot " + i);
        }

        [Test]
        public void ToolsNeverPushTheBuildPlanAndNothingIsAddedForBuildings()
        {
            var entries = Compose(AllTools(), new Consumables(), true, new HotbarPins());
            for (int i = 0; i < Hotbar.MaxToolSlots; i++) Assert.AreEqual(HotbarKind.Tool, entries[i].Kind, "slot " + i);
            Assert.AreEqual(HotbarKind.BuildTool, entries[Hotbar.BuildPlanSlot].Kind);
            Assert.AreEqual(HotbarKind.Scanner, entries[7].Kind, "The scanner takes the first slot behind the build plan.");
            foreach (HotbarEntry entry in entries) Assert.AreNotEqual(HotbarKind.Building, entry.Kind);
        }

        [Test]
        public void ConsumablesAndScannerFillTheSlotsBehindTheBuildPlan()
        {
            var stock = new Consumables();
            stock.Restore(new[] { 5, 0 });
            var entries = Compose(new MiningTools(), stock, true, new HotbarPins());
            Assert.AreEqual(HotbarKind.Consumable, entries[7].Kind);
            Assert.AreEqual(5, entries[7].Count);
            Assert.AreEqual(HotbarKind.Scanner, entries[8].Kind);
            Assert.AreEqual(HotbarKind.Empty, entries[9].Kind);
        }

        [Test]
        public void APinKeepsItsSlotAndAutomaticTilesMoveOn()
        {
            var tools = new MiningTools();
            var pins = new HotbarPins();
            Assert.IsTrue(pins.TrySet(7, "sorter", tools, out _));
            var stock = new Consumables();
            stock.Restore(new[] { 5, 0 });
            var entries = Compose(tools, stock, true, pins);
            Assert.AreEqual(HotbarKind.Pin, entries[7].Kind);
            Assert.AreEqual("sorter", entries[7].Pin);
            Assert.AreEqual(HotbarKind.Consumable, entries[8].Kind);
            Assert.AreEqual(HotbarKind.Scanner, entries[9].Kind);
        }

        [Test]
        public void AFullBarLeavesOutTheAutomaticTileWithoutRoom()
        {
            var tools = AllTools();
            var pins = new HotbarPins();
            Assert.IsTrue(pins.TrySet(7, "sorter", tools, out _));
            Assert.IsTrue(pins.TrySet(8, "buffer", tools, out _));
            Assert.IsTrue(pins.TrySet(9, "mast", tools, out _));
            var stock = new Consumables();
            stock.Restore(new[] { 5, 0 });
            var entries = Compose(tools, stock, true, pins);
            Assert.AreEqual(Hotbar.MaxSlots, entries.Count);
            foreach (HotbarEntry entry in entries)
            {
                Assert.AreNotEqual(HotbarKind.Consumable, entry.Kind, "No room: the pins keep their slots.");
                Assert.AreNotEqual(HotbarKind.Scanner, entry.Kind);
            }
            Assert.AreEqual("mast", entries[9].Pin);
        }

        [Test]
        public void TheBuildPlanSlotAndToolSlotsRefuseAPin()
        {
            var tools = new MiningTools();
            var pins = new HotbarPins();
            Assert.IsFalse(pins.TrySet(Hotbar.BuildPlanSlot, "sorter", tools, out string reason));
            Assert.AreEqual("hotbar.slotReserved", reason);
            Assert.IsFalse(pins.TrySet(0, "sorter", tools, out reason), "Slot 1 shows the pick.");
            Assert.AreEqual("hotbar.slotTool", reason);
            Assert.IsFalse(pins.TrySet(10, "sorter", tools, out reason));
            Assert.AreEqual("hotbar.slotInvalid", reason);
            Assert.IsFalse(pins.TrySet(8, "elevatorBase", tools, out reason), "Display entries cannot be placed.");
            Assert.AreEqual("hotbar.notPinnable", reason);
            Assert.IsFalse(pins.TrySet(8, "no-such-entry", tools, out reason));
            Assert.AreEqual("hotbar.notPinnable", reason);
            Assert.IsFalse(pins.Any);
        }

        [Test]
        public void APinBelowALaterToolTileIsHiddenButKept()
        {
            var tools = new MiningTools();
            var pins = new HotbarPins();
            Assert.IsTrue(pins.TrySet(3, "buffer", tools, out _), "Slot 4 is free while only the pick is owned.");
            Assert.AreEqual("buffer", Compose(tools, null, false, pins)[3].Pin);

            var entries = Compose(AllTools(), null, false, pins);
            Assert.AreEqual(HotbarKind.Tool, entries[3].Kind, "The tool tile wins.");
            Assert.AreEqual("buffer", pins.Get(3), "The pin stays stored.");
            Assert.AreEqual("buffer", Compose(tools, null, false, pins)[3].Pin, "It is back as soon as the slot is free again.");
        }

        [Test]
        public void PinningAnEntryAgainMovesItAndAnEmptyIdRemovesIt()
        {
            var tools = new MiningTools();
            var pins = new HotbarPins();
            Assert.IsTrue(pins.TrySet(8, "sorter", tools, out _));
            int revision = pins.Revision;
            Assert.IsTrue(pins.TrySet(9, "sorter", tools, out _));
            Assert.IsNull(pins.Get(8));
            Assert.AreEqual(9, pins.SlotOf("sorter"));
            Assert.Greater(pins.Revision, revision);

            Assert.IsTrue(pins.TrySet(9, "buffer", tools, out _), "A pin can be replaced.");
            Assert.AreEqual(-1, pins.SlotOf("sorter"));
            Assert.IsTrue(pins.TrySet(9, "", tools, out _));
            Assert.IsFalse(pins.Any);
            Assert.IsNull(pins.Capture(), "Nothing pinned: nothing in the save.");
        }

        [Test]
        public void PinsSurviveCaptureAndRestore()
        {
            var tools = new MiningTools();
            var pins = new HotbarPins();
            pins.TrySet(8, "sorter", tools, out _);
            pins.TrySet(2, "buffer", tools, out _);
            string[] saved = pins.Capture();
            Assert.AreEqual(Hotbar.MaxSlots, saved.Length);
            Assert.AreEqual("", saved[Hotbar.BuildPlanSlot]);
            Assert.IsTrue(HotbarPins.Validate(saved, out _));

            var loaded = new HotbarPins();
            loaded.Restore(saved);
            Assert.AreEqual("sorter", loaded.Get(8));
            Assert.AreEqual("buffer", loaded.Get(2));

            loaded.Restore(null);
            Assert.IsFalse(loaded.Any, "Older saves have no pins.");
        }

        [Test]
        public void ValidateRejectsBrokenPinLists()
        {
            Assert.IsTrue(HotbarPins.Validate(null, out _));
            Assert.IsTrue(HotbarPins.Validate(new string[0], out _));
            Assert.IsFalse(HotbarPins.Validate(new[] { "sorter" }, out _), "wrong length");

            var onPlan = new string[Hotbar.MaxSlots];
            onPlan[Hotbar.BuildPlanSlot] = "sorter";
            Assert.IsFalse(HotbarPins.Validate(onPlan, out _));

            var unknown = new string[Hotbar.MaxSlots];
            unknown[8] = "no-such-entry";
            Assert.IsFalse(HotbarPins.Validate(unknown, out _));

            var twice = new string[Hotbar.MaxSlots];
            twice[8] = "sorter";
            twice[9] = "sorter";
            Assert.IsFalse(HotbarPins.Validate(twice, out _));

            // A tolerant restore drops what Validate rejects.
            var pins = new HotbarPins();
            pins.Restore(twice);
            Assert.AreEqual("sorter", pins.Get(8));
            Assert.IsNull(pins.Get(9));
        }
    }
}
