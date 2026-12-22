using System;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    /// <summary>Result of one uplink tick.</summary>
    public readonly struct UplinkResult
    {
        /// <summary>Volume (cm³) moved from the backpack to the cannon in this tick (stage containers and sales).</summary>
        public readonly long Moved;
        /// <summary>Always None since the cannon sells what the stage does not take (kept for callers that show it).</summary>
        public readonly MaterialId Blocked;
        /// <summary>True if the backpack held no material of the freight program (nothing the uplink may move).</summary>
        public readonly bool NothingDeliverable;

        public UplinkResult(long moved, MaterialId blocked, bool nothingDeliverable)
        {
            Moved = moved;
            Blocked = blocked;
            NothingDeliverable = nothingDeliverable;
        }
    }

    /// <summary>HUD state of a backpack uplink.</summary>
    public enum UplinkStatus
    {
        /// <summary>No uplink stage bought.</summary>
        Off = 0,
        /// <summary>Deliverable material flows into the containers.</summary>
        Conveying = 1,
        /// <summary>No longer reported: the cannon takes every program material (stage container or sale).</summary>
        Backlog = 2,
        /// <summary>The backpack holds nothing the program accepts.</summary>
        NothingDeliverable = 3,
        /// <summary>Set by the caller: off the planet, station, loading.</summary>
        Paused = 4
    }

    /// <summary>
    /// Backpack uplink (skill "carry.remote", stages U1–U5): every 0.25 s a fixed volume budget moves from the personal
    /// backpack to the cannon through the regular <see cref="EarthFreight.Load(HarvestInventory, MaterialId, long)"/>
    /// path, exactly like unloading at the hopper or a beam chain: stage material fills its container, everything else
    /// is sold on the spot. Materials the stage still needs go first, then the other program materials in program
    /// order; materials outside the program never move. Unused budget is lost. Pure rule without Unity objects; it runs
    /// on the host or solo only.
    /// </summary>
    public static class PackUplink
    {
        /// <summary>Fixed tick length in seconds.</summary>
        public const float TickSeconds = .25f;
        /// <summary>At most this many ticks per call (frame); the excess time is dropped.</summary>
        public const int MaxTicksPerCall = 4;
        /// <summary>Highest stage.</summary>
        public const int MaxLevel = 5;

        /// <summary>Rate per stage in cm³ per second: 0.5 / 2 / 5 / 12.5 / 40 m³/s (index = stage).</summary>
        private static readonly long[] RatePerSecond =
        {
            0,
            HarvestInventory.CubicMetre / 2,
            2 * HarvestInventory.CubicMetre,
            5 * HarvestInventory.CubicMetre,
            25 * HarvestInventory.CubicMetre / 2,
            40 * HarvestInventory.CubicMetre
        };

        private static int Clamp(int level) => level <= 0 ? 0 : Math.Min(level, MaxLevel);

        /// <summary>Transfer rate of a stage in m³/s (0 for stage 0).</summary>
        public static float RateCubicMetresPerSecond(int level) => RatePerSecond[Clamp(level)] / (float)HarvestInventory.CubicMetre;

        /// <summary>Volume budget (cm³) of one 0.25-s tick: rate × 0.25 s, exact in integers.</summary>
        public static long BudgetPerTick(int level) => RatePerSecond[Clamp(level)] / 4;

        /// <summary>Order buffer for <see cref="Step"/>; allocate once per uplink and reuse it.</summary>
        public static MaterialId[] CreateScratch() => new MaterialId[HarvestInventory.MaterialSlots];

        /// <summary>
        /// One tick: moves at most <paramref name="budget"/> from the backpack into the containers. Contract materials with
        /// a remaining need first (in requirement order), then the other program materials in program order. Allocation-free: <paramref name="scratchOrder"/> needs at least
        /// <see cref="HarvestInventory.MaterialSlots"/> entries (<see cref="CreateScratch"/>).
        /// </summary>
        public static UplinkResult Step(HarvestInventory pack, EarthFreight freight, long budget, MaterialId[] scratchOrder)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            if (freight == null) throw new ArgumentNullException(nameof(freight));
            if (scratchOrder == null || scratchOrder.Length < freight.Program.Materials.Count)
                throw new ArgumentException("Reihenfolgepuffer zu klein.", nameof(scratchOrder));
            int count = Order(freight, scratchOrder);
            bool deliverable = false;
            for (int i = 0; i < count; i++)
                if (pack.AmountOf(scratchOrder[i]) > 0) { deliverable = true; break; }
            if (!deliverable) return new UplinkResult(0, MaterialId.None, true);
            long remaining = Math.Max(0, budget);
            long moved = 0;
            for (int pass = 0; pass < 2 && remaining > 0; pass++)
            {
                bool progress = false;
                for (int i = 0; i < count && remaining > 0; i++)
                {
                    var material = scratchOrder[i];
                    if (pack.AmountOf(material) == 0) continue;
                    long got = freight.Load(pack, material, remaining);
                    if (got <= 0) continue;
                    moved += got;
                    remaining -= got;
                    progress = true;
                }
                if (!progress) break;
            }
            return new UplinkResult(moved, MaterialId.None, false);
        }

        /// <summary>Read-only HUD state (Paused is decided by the caller). The cannon takes everything, so nothing backs up.</summary>
        public static UplinkStatus Status(HarvestInventory pack, EarthFreight freight, int level)
        {
            if (level <= 0 || pack == null || freight == null) return UplinkStatus.Off;
            var materials = freight.Program.Materials;
            for (int i = 0; i < materials.Count; i++)
                if (pack.AmountOf(materials[i].Id) > 0) return UplinkStatus.Conveying;
            return UplinkStatus.NothingDeliverable;
        }

        /// <summary>Fills the order: materials the stage containers still take, then the rest (sold on the spot).</summary>
        private static int Order(EarthFreight freight, MaterialId[] order)
        {
            int count = 0;
            var contract = freight.Contracts.Current;
            if (contract != null)
            {
                var requirements = contract.Requirements;
                for (int i = 0; i < requirements.Count; i++)
                {
                    var material = requirements[i].Material;
                    if (freight.NeededForContract(material) > 0) order[count++] = material;
                }
            }
            var materials = freight.Program.Materials;
            for (int i = 0; i < materials.Count; i++)
            {
                var material = materials[i].Id;
                if (!Contains(order, count, material)) order[count++] = material;
            }
            return count;
        }

        private static bool Contains(MaterialId[] order, int count, MaterialId material)
        {
            for (int i = 0; i < count; i++) if (order[i] == material) return true;
            return false;
        }
    }

    /// <summary>
    /// Fixed 0.25-s clock of a backpack uplink: whole ticks from frame time, at most four per call, the excess is
    /// dropped. Holds only time (never material) and is not saved; reset it on load and when leaving the planet.
    /// </summary>
    public sealed class UplinkClock
    {
        // Small tolerance so float frame times that add up to a tick boundary (e.g. 30 × 1/30 s) count as a full tick.
        private const double Epsilon = 1e-4;
        private double accumulated;

        public int Ticks(float dt)
        {
            if (!(dt > 0) || float.IsInfinity(dt)) return 0;
            accumulated += dt;
            double whole = Math.Floor((accumulated + Epsilon) / PackUplink.TickSeconds);
            if (whole < 1) return 0;
            if (whole > PackUplink.MaxTicksPerCall)
            {
                // A hitch: four ticks, the rest of the time is dropped (no burst).
                accumulated = 0;
                return PackUplink.MaxTicksPerCall;
            }
            int ticks = (int)whole;
            // May end a hair below zero after the tolerance; the next tick then waits that much longer (no drift).
            accumulated -= ticks * (double)PackUplink.TickSeconds;
            return ticks;
        }

        public void Reset() => accumulated = 0;
    }
}
