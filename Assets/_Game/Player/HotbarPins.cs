using System;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;

namespace PlanetHarvest.Player
{
    /// <summary>
    /// The player's own build shortcuts on the hotbar (pure state, ENTSCHEIDUNGEN.md #174): slot → id of a build entry
    /// (building catalogue or construction kit). Chosen in the build panel, replaced or removed there, kept per player in
    /// the save (<c>MinerSnapshot.hotbarPins</c>). The build plan slot is never assignable; a slot that currently shows
    /// a tool tile refuses a new pin, and a pin whose slot is later taken by a tool stays stored but hidden
    /// (<see cref="Hotbar.ComposeFixed"/>).
    /// </summary>
    public sealed class HotbarPins
    {
        private readonly string[] slots = new string[Hotbar.MaxSlots];

        /// <summary>Changes with every pin that is set, moved or removed.</summary>
        public int Revision { get; private set; }

        /// <summary>Pinned entry id of a slot, or null.</summary>
        public string Get(int slot) => slot >= 0 && slot < slots.Length && !string.IsNullOrEmpty(slots[slot]) ? slots[slot] : null;

        /// <summary>Slot an entry is pinned to, or −1.</summary>
        public int SlotOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < slots.Length; i++)
                if (string.Equals(slots[i], id, StringComparison.Ordinal)) return i;
            return -1;
        }

        /// <summary>True if any slot holds a pin.</summary>
        public bool Any
        {
            get
            {
                for (int i = 0; i < slots.Length; i++)
                    if (!string.IsNullOrEmpty(slots[i])) return true;
                return false;
            }
        }

        /// <summary>
        /// Pins <paramref name="id"/> to a slot (an empty id removes the pin of that slot). An entry is pinned once at
        /// most: pinning it again moves it. Refused with a text key for the build plan slot, a slot outside the bar, a
        /// slot that shows a tool tile, and ids that are no placeable build entry.
        /// </summary>
        public bool TrySet(int slot, string id, MiningTools tools, out string reason)
        {
            reason = null;
            if (slot < 0 || slot >= slots.Length) { reason = "hotbar.slotInvalid"; return false; }
            if (slot == Hotbar.BuildPlanSlot) { reason = "hotbar.slotReserved"; return false; }
            if (string.IsNullOrEmpty(id)) { Clear(slot); return true; }
            if (slot < Hotbar.ToolTiles(tools)) { reason = "hotbar.slotTool"; return false; }
            if (!IsPinnable(id)) { reason = "hotbar.notPinnable"; return false; }
            if (string.Equals(slots[slot], id, StringComparison.Ordinal)) return true;
            int old = SlotOf(id);
            if (old >= 0) slots[old] = null;
            slots[slot] = id;
            Revision++;
            return true;
        }

        /// <summary>Removes the pin of a slot. False if there was none.</summary>
        public bool Clear(int slot)
        {
            if (Get(slot) == null) return false;
            slots[slot] = null;
            Revision++;
            return true;
        }

        /// <summary>Save form: null without pins, otherwise one id per slot ("" = none).</summary>
        public string[] Capture()
        {
            if (!Any) return null;
            var copy = new string[slots.Length];
            for (int i = 0; i < slots.Length; i++) copy[i] = slots[i] ?? "";
            return copy;
        }

        /// <summary>
        /// Takes over saved pins. Tolerant: a missing or short list means no pins there; the build plan slot, unknown
        /// entries and repeated ids are dropped (use <see cref="Validate"/> to reject such a save instead).
        /// </summary>
        public void Restore(string[] pins)
        {
            Array.Clear(slots, 0, slots.Length);
            for (int i = 0; i < slots.Length; i++)
            {
                string id = pins != null && i < pins.Length ? pins[i] : null;
                if (i == Hotbar.BuildPlanSlot || !IsPinnable(id) || SlotOf(id) >= 0) continue;
                slots[i] = id;
            }
            Revision++;
        }

        /// <summary>Checks a saved pin list: empty or one entry per slot, nothing on the build plan, known ids, no id twice.</summary>
        public static bool Validate(string[] pins, out string problem)
        {
            problem = null;
            if (pins == null || pins.Length == 0) return true;
            if (pins.Length != Hotbar.MaxSlots) { problem = "Hotbar-Verknüpfungen haben die falsche Länge."; return false; }
            for (int i = 0; i < pins.Length; i++)
            {
                if (string.IsNullOrEmpty(pins[i])) continue;
                if (i == Hotbar.BuildPlanSlot) { problem = "Der Bauplan-Platz trägt eine Verknüpfung."; return false; }
                if (!IsPinnable(pins[i])) { problem = $"Unbekannte Hotbar-Verknüpfung {pins[i]}."; return false; }
                for (int k = 0; k < i; k++)
                    if (string.Equals(pins[k], pins[i], StringComparison.Ordinal))
                    {
                        problem = $"Hotbar-Verknüpfung {pins[i]} steht doppelt.";
                        return false;
                    }
            }
            return true;
        }

        /// <summary>True for every entry that can be placed: selectable catalogue entries and construction modules.</summary>
        public static bool IsPinnable(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (BuildingCatalog.TryGet(id, out BuildingEntry entry)) return entry.Selectable;
            return ConstructionCatalog.TryGet(id, out _);
        }
    }
}
