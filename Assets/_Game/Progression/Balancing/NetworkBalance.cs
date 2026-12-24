using System;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;

namespace PlanetHarvest.Progression.Balancing
{
    /// <summary>
    /// The logistics network's numbers of plan LOGISTIKNETZ chapter 11 as tables with their reasoning (ENTSCHEIDUNGEN.md #307):
    /// stores, cargo dock, collection drone station, chains per port and how they relate to the machines of the campaign. The rules
    /// (<see cref="BuildingCatalog"/>, <see cref="DockRules"/>, <see cref="CollectorRules"/>, <see cref="LogisticsTiers"/>) hold
    /// the values the game uses; NetworkBalanceTests keep both in step and measure the drone station against its model.
    /// Pure functions for EditMode tests and Docs/Balancing/LOGISTIK.md.
    /// </summary>
    public static class NetworkBalance
    {
        /// <summary>One row of a building table: volume (m³), price (credits) and first contract per level.</summary>
        public readonly struct StoreRow
        {
            public readonly string Id;
            public readonly int[] Volumes, Prices, Unlocks;

            public StoreRow(string id, int[] volumes, int[] prices, int[] unlocks)
            {
                Id = id;
                Volumes = volumes;
                Prices = prices;
                Unlocks = unlocks;
            }
        }

        /// <summary>Plan 11.3, 11.4, 11.5.</summary>
        public static readonly StoreRow[] Stores =
        {
            new StoreRow("buffer", new[] { 400, 1600, 6400 }, new[] { 250, 1500, 9000 }, new[] { StageGate.RobotWorks, StageGate.OpenPit, StageGate.AlloySmelter }),
            new StoreRow("silo", new[] { 1600, 6400, 25600 }, new[] { 400, 2400, 14000 }, new[] { StageGate.RobotWorks, StageGate.GreatEbb, StageGate.DrySea }),
            new StoreRow("greatstore", new[] { 40000, 160000 }, new[] { 60000, 250000 }, new[] { StageGate.DrySea, StageGate.CoreBore }),
            new StoreRow("dock", new[] { 2000, 8000, 30000 }, new[] { 1200, 9000, 60000 }, new[] { StageGate.OpenPit, StageGate.AlloySmelter, StageGate.DrySea }),
            new StoreRow("collector", new[] { 240, 1000, 4000 }, new[] { 2000, 12000, 50000 }, new[] { StageGate.OpenPit, StageGate.AlloySmelter, StageGate.DrySea })
        };

        /// <summary>Dock transfer per level (m³/s, plan 11.4).</summary>
        public static readonly int[] DockRates = { 40, 150, 500 };

        /// <summary>Largest load of the vehicles of each dock level's time (m³): giant drill, bucket wheel, hauler and crawler.</summary>
        public static readonly int[] DockVehicleLoads = { 2000, 8000, 30000 };

        /// <summary>
        /// Collection station per level (plan 11.5): drones, load (m³), speed (m/s), radius (m), docking (s) and the measured
        /// m³/min at two thirds of the radius. The plan's 360 / 1 200 / 4 200 counted one climb per leg; the drones climb to
        /// cruise height and come down at both ends, so the measurement gives 300 / 1 050 / 3 700 (#307).
        /// </summary>
        public static readonly int[] CollectorDrones = { 3, 4, 6 }, CollectorLoads = { 20, 50, 110 }, CollectorRadii = { 40, 70, 110 },
            CollectorRates = { 300, 1050, 3700 };
        public static readonly float[] CollectorSpeeds = { 12, 16, 22 }, CollectorDocking = { 2, 1.5f, 1 };

        /// <summary>Chains per port by logistics tier (E3).</summary>
        public static readonly int[] PortLines = { 1, 1, 2, 2, 3, 4 };

        /// <summary>
        /// One round of a collection drone (s): out and back at <paramref name="metres"/> from the pad, climbing to cruise
        /// height and down at both ends, and docking at the box and at the pad.
        /// </summary>
        public static double CollectorRoundSeconds(int level, double metres)
        {
            double speed = CollectorRules.SpeedOf(level);
            return 2 * metres / speed + 2 * 2 * CollectorRules.CruiseHeight / speed + 2 * CollectorRules.DockSeconds(level);
        }

        /// <summary>Model throughput of a station whose drones all fly to boxes at <paramref name="metres"/> (m³/min).</summary>
        public static double CollectorRate(int level, double metres) =>
            CollectorRules.DronesOf(level) * CollectorRules.LoadOf(level) * 60 / CollectorRoundSeconds(level, metres);

        /// <summary>At the mean distance of a circle's area: two thirds of the radius (m³/min).</summary>
        public static double CollectorMeanRate(int level) => CollectorRate(level, CollectorRules.RadiusOf(level) * 2.0 / 3);

        /// <summary>Seconds a dock of <paramref name="level"/> needs for the largest vehicle load of its time.</summary>
        public static double DockSeconds(int level) => DockVehicleLoads[level] / (double)DockRules.Rate(level);

        /// <summary>
        /// What all chains into one port can carry after <paramref name="completedContracts"/> (m³/min): chains per port
        /// (E3) times the best licensed beam.
        /// </summary>
        public static double PortCeiling(int completedContracts) =>
            LogisticsTiers.LinesPerPort(completedContracts) * LogisticsBalance.ChainRate(LogisticsBalance.LicensedTier(completedContracts));

        /// <summary>
        /// Ratio of the port ceiling to the output of an act's large machines (<see cref="ActPlan.MachineCubicMetresPerMinute"/>);
        /// 1 or more = one port alone carries everything they dig. Infinite for an act without machines.
        /// </summary>
        public static double PortShareOfMachines(int completedContracts, double machineCubicMetresPerMinute) =>
            machineCubicMetresPerMinute > 0 ? PortCeiling(completedContracts) / machineCubicMetresPerMinute : double.PositiveInfinity;
    }
}
