using System;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Drones
{
    /// <summary>Mission state of one drone (stable numbers: save and network).</summary>
    public enum DroneState : byte
    {
        /// <summary>Inside its hangar, inactive (hangar switched off, fleet stopped).</summary>
        Hangar = 0,
        /// <summary>Rising radially to cruise altitude.</summary>
        Climb = 1,
        /// <summary>Great-circle flight at cruise altitude.</summary>
        Cruise = 2,
        /// <summary>Descending to the target along the checked approach.</summary>
        Descend = 3,
        /// <summary>Cutting cells of an island (or taking a capsule).</summary>
        Mining = 4,
        /// <summary>Buffer full and the intake takes nothing: hovers, does not cut.</summary>
        Backlog = 5,
        /// <summary>Flying home (hangar or elevator park).</summary>
        Return = 6,
        /// <summary>Hovering at the elevator (hangar without support).</summary>
        Parked = 7,
        /// <summary>Ready at the hangar, no rest to clear.</summary>
        Idle = 8
    }

    /// <summary>What a drone is sent to (stable numbers).</summary>
    public enum DroneTargetKind : byte { None = 0, Island = 1, Capsule = 2 }

    /// <summary>Why an island is not assigned for a while (stable numbers).</summary>
    public enum DroneLockReason : byte
    {
        None = 0,
        /// <summary>No clear approach: waits 60 s, doubling per failure up to 10 min.</summary>
        Unreachable = 1,
        /// <summary>The rest is harder than the hangar level allows: locked until the next level.</summary>
        TooHard = 2,
        /// <summary>The rest is material outside the freight program: never cut by drones.</summary>
        Foreign = 3
    }

    /// <summary>
    /// Drone values (Plan §7). The per-level numbers come from <see cref="HangarTiers"/> (level index 0..2 = hangar level
    /// 1..3); this class adds the flight and dispatch rules.
    /// </summary>
    public static class DroneSettings
    {
        /// <summary>Cruise altitude above the highest terrain along the route (m).</summary>
        public const float CruiseClearance = 10f;
        /// <summary>Hover height above an island's top or a capsule while working (m).</summary>
        public const float HoverHeight = 3f;
        /// <summary>Shortest distance of an approach point from the hover point (m).</summary>
        public const float MinApproach = 6f;
        /// <summary>Position tolerance for "arrived" (m).</summary>
        public const float Arrival = .05f;
        /// <summary>First wait after a blocked approach and its ceiling (s).</summary>
        public const float UnreachableSeconds = 60f, UnreachableMaxSeconds = 600f;
        /// <summary>One drone per started 500 m³ of a target.</summary>
        public const int ReservationCubicMetres = 500;
        /// <summary>An idle drone looks for a new target at least this often (s); a finished job retargets at once.</summary>
        public const float RetargetSeconds = 2f;
        /// <summary>Transfer from the drone buffer into the intake, as a multiple of the cutting rate.</summary>
        public const float TransferFactor = 2f;
        /// <summary>Approach directions tried before a target counts as unreachable.</summary>
        public const int ApproachDirections = 6;
        /// <summary>Radius of the park ring around the elevator park point (m).</summary>
        public const float ParkRing = 6f;
        /// <summary>Highest hangar level index (0-based).</summary>
        public static int MaxLevel => HangarTiers.Count - 1;

        public static HangarTier Tier(int level) => HangarTiers.Tier(level);

        public static int ClampLevel(int level) => Math.Max(0, Math.Min(MaxLevel, level));

        public static int DronesPerHangar(int level) => Tier(level).Drones;

        /// <summary>Most drones one hangar can carry (highest level).</summary>
        public static int MaxDronesPerHangar => Tier(MaxLevel).Drones;

        public static float FlightSpeed(int level) => Tier(level).FlightSpeed;

        /// <summary>Cutting pace in cells (m³) per second.</summary>
        public static float CellsPerSecond(int level) => Tier(level).CubicMetresPerMinute / 60f;

        /// <summary>Buffer capacity in cm³ (<see cref="HarvestInventory"/> units).</summary>
        public static long BufferCapacity(int level) => Tier(level).BufferCubicMetres * HarvestInventory.CubicMetre;

        /// <summary>Largest buffer of any level (save validation).</summary>
        public static long MaxBufferCapacity => BufferCapacity(MaxLevel);

        /// <summary>Highest hardness class a drone of this level cuts.</summary>
        public static int Hardness(int level) => Tier(level).Hardness;

        public static Clearance ClearanceFor(int level) => new Clearance(Hardness(level));

        /// <summary>Search radius around the hangar (m); infinity = planet-wide.</summary>
        public static float SearchRadius(int level) => Tier(level).SearchRadius;

        /// <summary>Volume one uplink tick (0.25 s) moves from the buffer into the intake (cm³).</summary>
        public static long TransferPerTick(int level) =>
            (long)Math.Round(CellsPerSecond(level) * TransferFactor * PackUplink.TickSeconds * HarvestInventory.CubicMetre);

        /// <summary>Drones a target may bind: one per started 500 m³ (at least one).</summary>
        public static int Slots(long cubicMetres) =>
            (int)Math.Max(1, Math.Min(int.MaxValue, (cubicMetres + ReservationCubicMetres - 1) / ReservationCubicMetres));

        /// <summary>Wait after the n-th blocked approach in a row: 60 s, doubled per failure, at most 10 min.</summary>
        public static float UnreachableWait(int failures)
        {
            if (failures <= 1) return UnreachableSeconds;
            double wait = UnreachableSeconds * Math.Pow(2, Math.Min(failures - 1, 16));
            return (float)Math.Min(UnreachableMaxSeconds, wait);
        }

        /// <summary>Localisation key of a state (UI looks it up; German is the authored language).</summary>
        public static string StateKey(DroneState state) => state switch
        {
            DroneState.Hangar => "drone.state.hangar",
            DroneState.Climb => "drone.state.climb",
            DroneState.Cruise => "drone.state.cruise",
            DroneState.Descend => "drone.state.descend",
            DroneState.Mining => "drone.state.mining",
            DroneState.Backlog => "drone.state.backlog",
            DroneState.Return => "drone.state.return",
            DroneState.Parked => "drone.state.parked",
            _ => "drone.state.idle"
        };

        /// <summary>Localisation key of a lock reason ("drone.lock.tooHard" takes the hardness class as argument).</summary>
        public static string LockKey(DroneLockReason reason) => reason switch
        {
            DroneLockReason.Unreachable => "drone.lock.unreachable",
            DroneLockReason.TooHard => "drone.lock.tooHard",
            DroneLockReason.Foreign => "drone.lock.foreign",
            _ => ""
        };

        /// <summary>HUD notice when a hangar lost its support (fleet parks at the elevator).</summary>
        public const string HangarWithoutSupportKey = "drone.hangarNoSupport";
        /// <summary>HUD notice when the finale stops the fleet.</summary>
        public const string FleetReturnsKey = "drone.fleetReturns";
        /// <summary>HUD notice while the island index is incomplete (memory ceiling).</summary>
        public const string IndexIncompleteKey = "island.incomplete";
    }
}
