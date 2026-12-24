using System;
using System.IO;
using PlanetHarvest.Machines;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Parts of the running crew state ("update", ten times a second) that travel only when they changed. The host leaves a
    /// part out (<see cref="CrewSectionsSent"/>) and names it in a bit mask; the guest puts its last copy back in
    /// (<see cref="CrewSectionsHeld"/>) before it applies the state. The applied state is therefore always the complete one
    /// the host captured. A part without its bit was carried, also when it is empty.
    /// Poses, places, hand actions and who is linked are no part of this: they travel with every update.
    /// </summary>
    public static class CrewSections
    {
        public const int Freight = 1, Vehicles = 2, Fleet = 4, Precision = 8, Sweepers = 16, Water = 32, Licenses = 64;
        /// <summary>Sections before the kits (bits 0 to 6).</summary>
        internal const int Count = 7;
        private const int KitShift = 8;

        /// <summary>Bit of a crew seat's kit: backpack, tools, stages, skills, consumables and pins.</summary>
        public static int Kit(int seat) => 1 << (KitShift + seat);

        private static readonly MinerSnapshot Empty = new MinerSnapshot
        {
            amounts = Array.Empty<long>(), upgrades = Array.Empty<int>()
        };

        /// <summary>
        /// Copies what belongs to the kit (arrays are shared, not cloned). A field of <see cref="MinerSnapshot"/> that is
        /// missing here simply travels with every update.
        /// </summary>
        internal static void CopyKit(MinerSnapshot from, MinerSnapshot to)
        {
            to.active = from.active;
            to.owned = from.owned;
            to.amounts = from.amounts;
            to.upgrades = from.upgrades;
            to.skills = from.skills;
            to.consumables = from.consumables;
            to.toolLevels = from.toolLevels;
            to.scannerLevel = from.scannerLevel;
            to.hotbarPins = from.hotbarPins;
        }

        internal static void ClearKit(MinerSnapshot miner) => CopyKit(Empty, miner);
    }

    /// <summary>
    /// Host: what the linked guests hold of every section, as the exact text they received. All guests get every update, so
    /// one copy serves them all; after a join (<see cref="Forget"/>) the next update carries everything again.
    /// </summary>
    public sealed class CrewSectionsSent
    {
        // JsonUtility takes no bare arrays.
        [Serializable] private sealed class Robots { public RobotSnapshot[] list; }
        [Serializable] private sealed class Garage { public VehicleSnapshot[] list; }
        [Serializable] private sealed class LicenseList { public Progression.LicenseSnapshot[] list; }

        private readonly string[] sections = new string[CrewSections.Count];
        private readonly string[] kits = new string[CrewRoster.MaxPlayers];
        private readonly Robots robots = new Robots();
        private readonly Garage garage = new Garage();
        private readonly LicenseList licenses = new LicenseList();
        private readonly MinerSnapshot probe = new MinerSnapshot();

        /// <summary>The next update carries every section (a guest joined, a send failed).</summary>
        public void Forget()
        {
            Array.Clear(sections, 0, sections.Length);
            Array.Clear(kits, 0, kits.Length);
        }

        /// <summary>
        /// Takes every section out of <paramref name="state"/> that is the same as the last one sent and returns their bits.
        /// The caller must send the state to every linked guest, or call <see cref="Forget"/>.
        /// </summary>
        public int Strip(ExpeditionSnapshot state)
        {
            int same = 0;
            if (Unchanged(ref sections[0], JsonUtility.ToJson(state.freight))) { same |= CrewSections.Freight; state.freight = null; }
            garage.list = state.vehicles;
            if (Unchanged(ref sections[1], JsonUtility.ToJson(garage))) { same |= CrewSections.Vehicles; state.vehicles = null; }
            if (Unchanged(ref sections[2], Text(state.fleet))) { same |= CrewSections.Fleet; state.fleet = null; }
            if (Unchanged(ref sections[3], Text(state.precision))) { same |= CrewSections.Precision; state.precision = null; }
            if (Unchanged(ref sections[4], Text(state.sweepers))) { same |= CrewSections.Sweepers; state.sweepers = null; }
            if (Unchanged(ref sections[5], JsonUtility.ToJson(state.waterWorks))) { same |= CrewSections.Water; state.waterWorks = null; }
            licenses.list = state.licenses;
            if (Unchanged(ref sections[6], JsonUtility.ToJson(licenses))) { same |= CrewSections.Licenses; state.licenses = null; }
            garage.list = null;
            robots.list = null;
            licenses.list = null;
            same |= StripKit(state.host);
            if (state.guests != null)
                foreach (var member in state.guests) same |= StripKit(member);
            return same;
        }

        private int StripKit(MinerSnapshot miner)
        {
            if (miner == null) return 0;
            CrewSections.CopyKit(miner, probe);
            if (!Unchanged(ref kits[miner.seat], JsonUtility.ToJson(probe))) return 0;
            CrewSections.ClearKit(miner);
            return CrewSections.Kit(miner.seat);
        }

        private string Text(RobotSnapshot[] fleet)
        {
            robots.list = fleet;
            return JsonUtility.ToJson(robots);
        }

        private static bool Unchanged(ref string sent, string now)
        {
            if (string.Equals(sent, now, StringComparison.Ordinal)) return true;
            sent = now;
            return false;
        }
    }

    /// <summary>
    /// Guest: the last copy of every section. Applying a state only reads these copies, so the same one can be applied again
    /// with every update: whatever the guest changed locally meanwhile is corrected as if the host had sent it again.
    /// </summary>
    public sealed class CrewSectionsHeld
    {
        private Progression.FreightSnapshot freight;
        private VehicleSnapshot[] vehicles;
        private RobotSnapshot[] fleet, precision, sweepers;
        private Logistics.WaterWorksSnapshot water;
        private Progression.LicenseSnapshot[] licenses;
        private readonly MinerSnapshot[] kits = new MinerSnapshot[CrewRoster.MaxPlayers];
        /// <summary>Sections that arrived since the last <see cref="Clear"/>.</summary>
        private int known;

        /// <summary>A new world begins: nothing of the old one may fill a gap.</summary>
        public void Clear() => known = 0;

        /// <summary>
        /// Puts the sections named in <paramref name="same"/> back into a received state and remembers the others. Throws
        /// <see cref="InvalidDataException"/> when one is left out that never arrived.
        /// </summary>
        public void Fill(ExpeditionSnapshot state, int same)
        {
            if (Carried(same, CrewSections.Freight)) freight = state.freight; else state.freight = freight;
            if (Carried(same, CrewSections.Vehicles)) vehicles = state.vehicles; else state.vehicles = vehicles;
            if (Carried(same, CrewSections.Fleet)) fleet = state.fleet; else state.fleet = fleet;
            if (Carried(same, CrewSections.Precision)) precision = state.precision; else state.precision = precision;
            if (Carried(same, CrewSections.Sweepers)) sweepers = state.sweepers; else state.sweepers = sweepers;
            if (Carried(same, CrewSections.Water)) water = state.waterWorks; else state.waterWorks = water;
            if (Carried(same, CrewSections.Licenses)) licenses = state.licenses; else state.licenses = licenses;
            FillKit(state.host, same);
            if (state.guests != null)
                foreach (var member in state.guests) FillKit(member, same);
        }

        private void FillKit(MinerSnapshot miner, int same)
        {
            if (miner == null) return; // the validation of the state refuses it
            if ((uint)miner.seat >= CrewRoster.MaxPlayers) throw new InvalidDataException("Ungültiger Crewplatz.");
            var held = kits[miner.seat] ??= new MinerSnapshot();
            if (Carried(same, CrewSections.Kit(miner.seat))) CrewSections.CopyKit(miner, held);
            else CrewSections.CopyKit(held, miner);
        }

        private bool Carried(int same, int section)
        {
            if ((same & section) == 0) { known |= section; return true; }
            if ((known & section) == 0) throw new InvalidDataException("Weltstand unvollständig.");
            return false;
        }
    }
}
