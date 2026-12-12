using System;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>What a robot does. Values are save data.</summary>
    public enum RobotState
    {
        Stopped = 0,
        Working = 1,
        /// <summary>Hopper full; waits for unloading.</summary>
        Full = 2,
        /// <summary>The order ended, see <see cref="RobotEnd"/>.</summary>
        Finished = 3
    }

    /// <summary>Why a robot's order ended. Values are save data: append only.</summary>
    public enum RobotEnd
    {
        None = 0,
        /// <summary>The chosen depth is reached.</summary>
        Depth = 1,
        /// <summary>The player ended the order; the robot waits at its stand.</summary>
        Recalled = 2,
        /// <summary>A whole shell of the zone is too hard.</summary>
        TooHard = 3,
        /// <summary>The core shell is reached; it stays manual work.</summary>
        Core = 4,
        /// <summary>Four zones become one below this depth and another robot still works there.</summary>
        Shared = 5
    }

    /// <summary>
    /// What the HUD and the status light show for a robot. Derived from <see cref="RobotState"/>, <see cref="RobotEnd"/>, the
    /// taker check and the hardness counters; never saved.
    /// </summary>
    public enum RobotStatus
    {
        Stopped = 0,
        Working = 1,
        /// <summary>Hopper full and a taker in range, but the taker is full too (backlog in the chain).</summary>
        Backlog = 2,
        /// <summary>Hopper full and no taker within unload range of the zone takes (some of) its material.</summary>
        NoTaker = 3,
        Finished = 4,
        /// <summary>Finished, but cells too hard for the robot were left standing.</summary>
        FinishedWithRest = 5,
        /// <summary>The robot's layer is done; another robot continues in the shared zone below.</summary>
        Shared = 6,
        /// <summary>The core shell is reached.</summary>
        AtCore = 7
    }

    /// <summary>
    /// Robot types. Values are save data (<see cref="RobotSnapshot.kind"/>) and the ids of <see cref="RobotCatalog"/>:
    /// append only.
    /// </summary>
    public enum RobotClass
    {
        /// <summary>The precision robot: small zones, material filter.</summary>
        Precision = 0,
        /// <summary>The giant mining robot: large zones, thick shells.</summary>
        Giant = 1,
        /// <summary>The area sweeper: wide zones, thin shells.</summary>
        Sweeper = 2
    }

    /// <summary>
    /// Where a robot or another source unloads from: a point, or a robot zone measured sideways from its edge
    /// (<see cref="ZoneGrid.Distance"/>), so a deep shaft or a large zone never cuts a robot off from its taker.
    /// </summary>
    public readonly struct RobotReach
    {
        private readonly ZoneGrid grid;
        private readonly RobotZone zone;
        private readonly Matrix4x4 toPlanet;
        private readonly Vector3 point;
        /// <summary>Takers up to this distance (m) take the load.</summary>
        public readonly float Range;

        public RobotReach(Vector3 world, float range)
        {
            grid = null;
            zone = default;
            toPlanet = default;
            point = world;
            Range = range;
        }

        /// <param name="worldToPlanet">The planet's world-to-local matrix.</param>
        public RobotReach(ZoneGrid grid, in RobotZone zone, in Matrix4x4 worldToPlanet, float range)
        {
            this.grid = grid;
            this.zone = zone;
            toPlanet = worldToPlanet;
            point = default;
            Range = range;
        }

        /// <summary>Distance (m) to a world point: sideways to the zone's edge (0 inside its column), or to the point.</summary>
        public float Distance(Vector3 world) =>
            grid != null ? grid.Distance(in zone, toPlanet.MultiplyPoint3x4(world)) : Vector3.Distance(point, world);
    }

    /// <summary>
    /// Further takers of robot loads next to the beam hoppers (buffer store …). Implementations move material only by
    /// <see cref="HarvestInventory.TransferTo(HarvestInventory, MaterialId, long)"/>, so every cubic metre stays booked once.
    /// </summary>
    public interface IRobotTaker
    {
        /// <summary>Whether a taker in reach accepts the material at all (full or not).</summary>
        bool Takes(MaterialId material, in RobotReach reach);
        /// <summary>World point of the nearest taker in reach of any material (preview); false without one.</summary>
        bool TryNearest(in RobotReach reach, out Vector3 world);
        /// <summary>Moves what the takers in reach accept from <paramref name="source"/>; returns the moved volume.</summary>
        long Feed(HarvestInventory source, in RobotReach reach);
    }

    /// <summary>Pure helpers shared by all robot types (hopper transfers, taker check, status).</summary>
    public static class RobotHopper
    {
        /// <summary>Highest hardness class a save may report as refused (sanity limit of the validation).</summary>
        public const int MaxHardness = 16;

        /// <summary>
        /// Materials in <paramref name="hopper"/> that no taker accepts: the first of them and their total volume
        /// (<see cref="MaterialId.None"/> and 0 when every held material has a taker or the hopper is empty). No allocation.
        /// </summary>
        public static MaterialId Untaken(HarvestInventory hopper, Func<MaterialId, bool> takes, out long volume)
        {
            volume = 0;
            var first = MaterialId.None;
            if (hopper == null || hopper.Amount == 0) return first;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                long amount = hopper.AmountOf(material);
                if (amount <= 0 || (takes != null && takes(material))) continue;
                if (first == MaterialId.None) first = material;
                volume += amount;
            }
            return first;
        }

        /// <summary>Material without a taker may fill half the hopper, then it has to go into a capsule.</summary>
        public static bool MustSpill(HarvestInventory hopper, long untaken) => untaken > 0 && untaken * 2 >= hopper.Capacity;

        /// <summary>
        /// Moves every material without a taker into a salvage capsule at the planet-local <paramref name="point"/>;
        /// <paramref name="spill"/> is an empty carrier of at least the hopper's size. False, with everything still in the
        /// hopper, when no capsule can be dropped there. No allocation beyond a new capsule.
        /// </summary>
        public static bool TrySpill(HarvestInventory hopper, Func<MaterialId, bool> takes, HarvestInventory spill,
            Logistics.SalvageCapsules capsules, UnityEngine.Vector3 point)
        {
            if (capsules == null || !capsules.CanDrop(point)) return false;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (hopper.AmountOf((MaterialId)m) > 0 && !takes((MaterialId)m)) hopper.TransferTo(spill, (MaterialId)m);
            if (capsules.Drop(point, spill) >= 0) return true;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) spill.TransferTo(hopper, (MaterialId)m);
            return false;
        }

        /// <summary>Material with the largest volume in a hopper, <see cref="MaterialId.None"/> when it is empty.</summary>
        public static MaterialId Largest(HarvestInventory hopper)
        {
            var best = MaterialId.None;
            long most = 0;
            for (int m = 1; hopper != null && m < HarvestInventory.MaterialSlots; m++)
            {
                long amount = hopper.AmountOf((MaterialId)m);
                if (amount <= most) continue;
                most = amount;
                best = (MaterialId)m;
            }
            return best;
        }

        public static MaterialId Untaken(HarvestInventory hopper, Func<MaterialId, bool> takes) => Untaken(hopper, takes, out _);

        /// <summary>
        /// Moves the whole content of <paramref name="source"/> into <paramref name="target"/>, or nothing at all: false
        /// (and both unchanged) when the target cannot take every material completely. Every unit stays booked once.
        /// </summary>
        public static bool TryEmptyInto(HarvestInventory source, HarvestInventory target)
        {
            if (source == null || target == null || ReferenceEquals(source, target) || source.InTransit || target.InTransit) return false;
            if (source.Amount == 0) return true;
            // Both limits of the target: bulk only in its base part, everything within base part and ore compartment.
            if (target.Capacity - target.BulkAmount < source.BulkAmount || target.FreeForOre < source.Amount) return false;
            long[] moved = null;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                long amount = source.AmountOf(material);
                if (amount == 0) continue;
                long done = source.TransferTo(target, material, amount);
                if (done > 0) (moved ??= new long[HarvestInventory.MaterialSlots])[m] = done;
                if (done == amount) continue;
                // The target refuses a material (single-material inventory): put everything back.
                if (moved != null)
                    for (int k = 1; k < moved.Length; k++)
                        if (moved[k] > 0) target.TransferTo(source, (MaterialId)k, moved[k]);
                return false;
            }
            return true;
        }

        /// <summary>Display status from the saved state, the end of the order, the taker check and the left-standing cells.</summary>
        public static RobotStatus StatusOf(RobotState state, RobotEnd end, bool noTaker, bool rest) => state switch
        {
            RobotState.Working => RobotStatus.Working,
            RobotState.Full => noTaker ? RobotStatus.NoTaker : RobotStatus.Backlog,
            RobotState.Finished => end == RobotEnd.Shared ? RobotStatus.Shared : end == RobotEnd.Core ? RobotStatus.AtCore
                : rest ? RobotStatus.FinishedWithRest : RobotStatus.Finished,
            _ => RobotStatus.Stopped
        };
    }

    /// <summary>One placed robot in a save and in the network state (version 21).</summary>
    [Serializable]
    public sealed class RobotSnapshot
    {
        /// <summary><see cref="RobotClass"/> of the entry.</summary>
        public int kind;
        /// <summary>Address of the zone being worked (<see cref="RobotZone"/>).</summary>
        public int face, band, side, u, v;
        /// <summary>Lowest radius the robot digs to (m); 0 = down to the core shell.</summary>
        public int floor;
        /// <summary>Shell and piece being worked (<see cref="ZonePlan"/>).</summary>
        public int shell, piece;
        public RobotState state;
        public RobotEnd end;
        /// <summary>Planet-local place the player put the robot on, and the confirmed facing.</summary>
        public Vector3 stand, facing;
        /// <summary>Radius of the ceiling above the stand (m), 0 = open sky.</summary>
        public int roof;
        /// <summary>Material filter (<see cref="MaterialFilter"/>, precision robots only); 0 = every material.</summary>
        public int filter;
        /// <summary>Cells left standing as too hard since the order began, and their hardest class.</summary>
        public int refused, hardest;
        /// <summary>Hopper indexed by <see cref="MaterialId"/>.</summary>
        public long[] hopper;
        /// <summary>Stable robot id within its type (version 24, #237); 0 in older saves (assigned on load).</summary>
        public int id;
        /// <summary>Planet-local foot of the robot's box (version 24); zero in older saves (put at the zone edge on load).</summary>
        public Vector3 box;

        public RobotZone Zone => new RobotZone(face, band, side, u, v);
    }
}
