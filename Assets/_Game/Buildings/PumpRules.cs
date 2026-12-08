using System;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Buildings
{
    /// <summary>What a pump does right now. Derived from the saved state on host and guest alike, never sent.</summary>
    public enum PumpStatus
    {
        /// <summary>Draws water into its tank.</summary>
        Pumping = 0,
        /// <summary>Tank full: waits until a chain, a ball tank or a player takes water.</summary>
        Full = 1,
        /// <summary>The water line has sunk out of its reach (too deep, too far): move it closer or lower.</summary>
        OutOfReach = 2,
        /// <summary>The body it stands at is empty.</summary>
        Empty = 3,
        /// <summary>Switched off, being moved or without support.</summary>
        Paused = 4,
        /// <summary>No water body within reach at all.</summary>
        NoWater = 5
    }

    /// <summary>
    /// The pumps (pure): shore pump, floating pump and suction tower draw water from the body their intake reaches
    /// (<see cref="WaterIntake"/>) into their own tank (<see cref="Building.Content"/>, water only), at a rate per kind and
    /// level times the pump hub factor (<see cref="PumpHubRules.Factor"/>). No timer is saved: a step moves
    /// rate × time, the fraction of a cm³ stays with the caller. Water only moves reservoir → tank → ball tank / chain
    /// hopper / backpack through <see cref="WaterWorks.Draw"/> and <see cref="HarvestInventory.TransferTo(HarvestInventory, MaterialId, long)"/>,
    /// so every cubic metre stays booked exactly once.
    /// </summary>
    public static class PumpRules
    {
        /// <summary>Shore pumps allowed from contract 1, 6 and 9 on.</summary>
        public const int ShoreSecondContracts = 6, ShoreThirdContracts = 9;
        public const int FloatPumpLimit = 3, SuctionTowerLimit = 2, BallTankLimit = 6;
        /// <summary>A pump hands its tank over to a ball tank within this distance (metres, outlet to tank top).</summary>
        public const float HandoverRange = 16;
        /// <summary>The floating pump's hand-over beam reaches this far (it stands out on the water).</summary>
        public const float FloatHandoverRange = 64;
        /// <summary>Chain hoppers within this distance of a pump's or ball tank's outlet are fed.</summary>
        public const float SupplyRange = 12;
        /// <summary>A floating pump needs at least this much water under every corner when it is placed (metres).</summary>
        public const float FloatMinDepth = 1.2f;
        /// <summary>A floating pump lies this deep in the water (metres below the line).</summary>
        public const float FloatDraft = .35f;

        private static readonly int[] ShoreRates = { 40 }, FloatRates = { 80, 160 }, TowerRates = { 240, 400 };

        /// <summary>Shore pump, floating pump or suction tower.</summary>
        public static bool IsPump(BuildingKind kind) =>
            kind == BuildingKind.ShorePump || kind == BuildingKind.FloatPump || kind == BuildingKind.SuctionTower;

        /// <summary>Kinds whose content is water only: the pumps and the ball tank.</summary>
        public static bool HoldsWater(BuildingKind kind) => IsPump(kind) || kind == BuildingKind.BallTank;

        /// <summary>Stands on the water instead of the ground.</summary>
        public static bool Floats(BuildingKind kind) => kind == BuildingKind.FloatPump;

        /// <summary>Base rate of a pump level in m³ per minute (0 for other kinds).</summary>
        public static int CubicMetresPerMinute(BuildingKind kind, int level)
        {
            int[] rates = kind == BuildingKind.ShorePump ? ShoreRates : kind == BuildingKind.FloatPump ? FloatRates
                : kind == BuildingKind.SuctionTower ? TowerRates : null;
            if (rates == null) return 0;
            return rates[level < 0 ? 0 : level >= rates.Length ? rates.Length - 1 : level];
        }

        /// <summary>Rate with the pump hub factor in m³ per minute.</summary>
        public static float CubicMetresPerMinute(BuildingKind kind, int level, int hubLevel) =>
            CubicMetresPerMinute(kind, level) * PumpHubRules.Factor(hubLevel);

        /// <summary>Rate with the pump hub factor in cm³ per second.</summary>
        public static double Rate(BuildingKind kind, int level, int hubLevel) =>
            CubicMetresPerMinute(kind, level) * (double)PumpHubRules.Factor(hubLevel) * HarvestInventory.CubicMetre / 60.0;

        /// <summary>Horizontal reach of a pump's intake (metres from its centre).</summary>
        public static float Reach(BuildingKind kind) =>
            kind == BuildingKind.ShorePump ? 24 : kind == BuildingKind.SuctionTower ? 60 : kind == BuildingKind.FloatPump ? 10 : 0;

        /// <summary>Highest distance from the pump's foot down to the water line it still draws from (metres).</summary>
        public static float Lift(BuildingKind kind) =>
            kind == BuildingKind.ShorePump ? 6 : kind == BuildingKind.SuctionTower ? 34 : float.PositiveInfinity;

        /// <summary>Hand-over range of a pump kind to ball tanks.</summary>
        public static float HandoverRangeOf(BuildingKind kind) => kind == BuildingKind.FloatPump ? FloatHandoverRange : HandoverRange;

        /// <summary>Shore pumps allowed after a number of completed contracts.</summary>
        public static int ShoreLimit(int completedContracts) =>
            completedContracts >= ShoreThirdContracts ? 4 : completedContracts >= ShoreSecondContracts ? 2 : 1;

        /// <summary>
        /// Volume (cm³) a pump must leave in its body: the share below the lowest water line its intake reaches
        /// (<see cref="WaterIntakeSpot.FloorFill"/>).
        /// </summary>
        public static long FloorVolume(long capacity, float floorFill)
        {
            if (!(floorFill > 0)) return 0;
            if (floorFill >= 1) return capacity;
            return (long)Math.Ceiling(capacity * (double)floorFill);
        }

        /// <summary>
        /// One pump step: draws rate × seconds (plus the carried fraction) from the body into the tank, at most what the
        /// tank takes and what lies above the pump's floor. Returns the moved volume (cm³).
        /// </summary>
        public static long Advance(WaterWorks works, int body, float floorFill, HarvestInventory tank, double rate, float seconds,
            ref double carry)
        {
            if (works == null || tank == null || !(rate > 0) || !(seconds > 0)) return 0;
            double due = rate * seconds + carry;
            long want = (long)due;
            carry = due - want;
            if (want <= 0) return 0;
            long room = tank.FreeFor(MaterialId.Water);
            long available = works.Remaining(body) - FloorVolume(works.Capacity(body), floorFill);
            long volume = Math.Min(want, Math.Min(room, available));
            if (volume <= 0)
            {
                // Nothing to catch up on later: a waiting pump does not store strokes.
                carry = 0;
                return 0;
            }
            long taken = works.Draw(body, volume);
            if (taken > 0 && !tank.TryAdd(MaterialId.Water, taken))
                throw new InvalidOperationException("Der Pumpentank hat das gezogene Wasser nicht aufgenommen.");
            return taken;
        }

        /// <summary>What a pump does: paused, no body, tank full, body empty, water line out of reach, or pumping.</summary>
        public static PumpStatus StatusOf(Building pump, WaterWorks works, in WaterIntakeSpot spot)
        {
            if (pump == null || pump.Paused) return PumpStatus.Paused;
            if (!spot.Found || works == null) return PumpStatus.NoWater;
            if (pump.Content != null && pump.Content.FreeFor(MaterialId.Water) <= 0) return PumpStatus.Full;
            long remaining = works.Remaining(spot.Body);
            if (remaining <= 0) return PumpStatus.Empty;
            return remaining > FloorVolume(works.Capacity(spot.Body), spot.FloorFill) ? PumpStatus.Pumping : PumpStatus.OutOfReach;
        }

        /// <summary>Moves what fits from a pump's tank into a ball tank. Returns the moved volume.</summary>
        public static long Handover(HarvestInventory pumpTank, HarvestInventory ballTank)
        {
            if (pumpTank == null || ballTank == null || pumpTank.Amount <= 0) return 0;
            return pumpTank.TransferTo(ballTank, MaterialId.Water);
        }

        /// <summary>
        /// E at a pump or ball tank: the tank's water into the backpack (what fits); a ball tank also takes the backpack's
        /// water when it has none to give. Returns the moved volume, positive = into the backpack, negative = stored.
        /// </summary>
        public static long Use(Building building, HarvestInventory pack)
        {
            if (building?.Content == null || pack == null) return 0;
            long taken = building.Content.TransferTo(pack, MaterialId.Water);
            if (taken > 0 || building.Kind != BuildingKind.BallTank) return taken;
            return -pack.TransferTo(building.Content, MaterialId.Water);
        }

        /// <summary>Metres a floating building rides above its saved foot (the bed): the water line minus its draft, never below the bed.</summary>
        public static float FloatLift(float waterLine, float footRadius) => Math.Max(0, waterLine - FloatDraft - footRadius);
    }
}
