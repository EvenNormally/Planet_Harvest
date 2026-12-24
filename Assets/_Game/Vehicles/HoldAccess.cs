using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Access by hand to the hold of a vehicle (#475, the hover hauler): a crew member who rides it or stands next to it moves
    /// material between the backpack and the hold, one material or everything. Pure; solo, host and guest use the same
    /// functions, and every move is one <see cref="HarvestInventory.TransferTo(HarvestInventory, MaterialId)"/>, so the
    /// material balance holds (backpack and holds are both counted).
    /// </summary>
    public static class HoldAccess
    {
        /// <summary>Seconds the interact key must be held to stow the backpack; a shorter press uses the vehicle (get on, get off).</summary>
        public const float HoldSeconds = .55f;
        /// <summary>Seconds of the hold that show no ring yet: a tap stays a tap.</summary>
        public const float TapSeconds = .18f;
        /// <summary>Metres beyond the boarding distance from which the hold can still be reached on foot.</summary>
        public const float ExtraReach = 1.5f;

        /// <summary>The hold of this type can be reached by hand.</summary>
        public static bool Open(VehicleKind kind) => (uint)kind < VehicleBay.Count && VehicleBay.Spec(kind).OpenHold;

        /// <summary>Riding it, or on foot within reach of where it is now.</summary>
        public static bool InReach(VehicleKind kind, bool rides, Vector3 player, Vector3 vehicle)
        {
            if (!Open(kind)) return false;
            if (rides) return true;
            float reach = VehicleBay.Spec(kind).MountReach + ExtraReach;
            return (player - vehicle).sqrMagnitude <= reach * reach;
        }

        /// <summary>Backpack → hold: one material, or everything for <see cref="MaterialId.None"/>. Returns the moved volume.</summary>
        public static long Stow(HarvestInventory pack, HarvestInventory hold, MaterialId material = MaterialId.None) => Move(pack, hold, material);

        /// <summary>Hold → backpack, as far as the backpack has room. Returns the moved volume.</summary>
        public static long Take(HarvestInventory hold, HarvestInventory pack, MaterialId material = MaterialId.None) => Move(hold, pack, material);

        private static long Move(HarvestInventory from, HarvestInventory to, MaterialId material)
        {
            if (from == null || to == null || ReferenceEquals(from, to) || (uint)material >= HarvestInventory.MaterialSlots) return 0;
            if (material != MaterialId.None) return from.TransferTo(to, material);
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) moved += from.TransferTo(to, (MaterialId)m);
            return moved;
        }

        /// <summary>Text key for the result of a move (the moved volume in m³ is its argument where something moved).</summary>
        public static string ResultKey(long moved, bool stow, HarvestInventory pack, HarvestInventory hold)
        {
            if (moved > 0) return stow ? "hold.stowed" : "hold.taken";
            if (stow) return pack == null || pack.Amount == 0 ? "hold.packEmpty" : "hold.full";
            return hold == null || hold.Amount == 0 ? "hold.empty" : "hold.packFull";
        }
    }
}
