using System;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Buildings
{
    /// <summary>Values of one drone hangar level (plan §7.3). Data only; the drone logic comes later.</summary>
    public readonly struct HangarTier
    {
        public readonly int Drones;
        /// <summary>Search radius in metres; <see cref="float.PositiveInfinity"/> = planet-wide.</summary>
        public readonly float SearchRadius;
        /// <summary>Flight speed in m/s.</summary>
        public readonly float FlightSpeed;
        /// <summary>Mining rate per drone in m³ per minute.</summary>
        public readonly float CubicMetresPerMinute;
        /// <summary>Drone buffer in m³.</summary>
        public readonly int BufferCubicMetres;
        /// <summary>Highest hardness class a drone of this level mines.</summary>
        public readonly int Hardness;
        public readonly int Price;
        /// <summary>Completed contracts the level needs.</summary>
        public readonly int Contracts;

        public HangarTier(int drones, float searchRadius, float flightSpeed, float cubicMetresPerMinute, int bufferCubicMetres,
            int hardness, int price, int contracts)
        {
            Drones = drones;
            SearchRadius = searchRadius;
            FlightSpeed = flightSpeed;
            CubicMetresPerMinute = cubicMetresPerMinute;
            BufferCubicMetres = bufferCubicMetres;
            Hardness = hardness;
            Price = price;
            Contracts = contracts;
        }
    }

    /// <summary>Drone hangar levels 1-3 (plan §7.3) and the fleet limit.</summary>
    public static class HangarTiers
    {
        public const int Count = 3;
        /// <summary>At most two hangars: 12 drones, 7 200 m³/min.</summary>
        public const int MaxHangars = BuildingCatalog.HangarLimit;

        private static readonly HangarTier[] tiers =
        {
            new HangarTier(2, 200, 14, 90, 30, 3, 6000, Gate.AlloySmelter),
            new HangarTier(4, 400, 20, 240, 80, 4, 40000, Gate.DrySea),
            new HangarTier(6, float.PositiveInfinity, 28, 600, 200, 5, 150000, Gate.CoreBore)
        };

        /// <summary>Level 0..2 (clamped).</summary>
        public static HangarTier Tier(int level) => tiers[Math.Max(0, Math.Min(Count - 1, level))];

        internal static int[] Prices()
        {
            var result = new int[Count];
            for (int i = 0; i < Count; i++) result[i] = tiers[i].Price;
            return result;
        }

        internal static int[] Contracts()
        {
            var result = new int[Count];
            for (int i = 0; i < Count; i++) result[i] = tiers[i].Contracts;
            return result;
        }
    }

    /// <summary>Field teleporter limits (plan §4): one pad, two after the Great Ebb stage (BuildingCatalog.SecondTeleporterContracts). The logic comes later.</summary>
    public static class TeleporterRules
    {
        public static int Limit(int completedContracts) =>
            completedContracts >= BuildingCatalog.SecondTeleporterContracts ? 2 : 1;
    }
}
