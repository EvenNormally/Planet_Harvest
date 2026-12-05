using System;

namespace PlanetHarvest.Buildings
{
    /// <summary>Robot types whose limits and hardness depend on the robot depot (plan §5.1).</summary>
    public enum DepotRobot
    {
        /// <summary>Precision robot (the former drill robot).</summary>
        Precision = 0,
        /// <summary>Area sweeper: needs a depot, never more than H2.</summary>
        Sweeper = 1,
        Giant = 2
    }

    /// <summary>
    /// Robot depot rules as pure queries (plan §5.1). The depot level is the highest level of any standing depot:
    /// -1 = no depot, 0 = level 1, 1 = level 2.
    /// </summary>
    public static class DepotRules
    {
        /// <summary>Highest depot level index (level 2).</summary>
        public const int HighestLevel = 1;

        // Columns: no depot, depot level 1, depot level 2.
        private static readonly int[] PrecisionLimits = { 1, 3, 5 };
        private static readonly int[] SweeperLimits = { 0, 2, 4 };
        private static readonly int[] GiantLimits = { 6, 6, 6 };

        private static int Column(int depotLevel) => depotLevel < 0 ? 0 : Math.Min(depotLevel, HighestLevel) + 1;

        /// <summary>How many robots of a type may stand: precision 1 / 3 / 5, sweeper 0 / 2 / 4, giant 6.</summary>
        public static int Limit(DepotRobot robot, int depotLevel)
        {
            int column = Column(depotLevel);
            switch (robot)
            {
                case DepotRobot.Precision: return PrecisionLimits[column];
                case DepotRobot.Sweeper: return SweeperLimits[column];
                case DepotRobot.Giant: return GiantLimits[column];
                default: return 0;
            }
        }

        /// <summary>
        /// Extra hardness class from depot level 2 (precision H2 → H3, giant H3 → H4). The sweeper never gets one. The
        /// contract floors of decision #143 (H4 only from contract 9) stay with the hardness gate of the robot.
        /// </summary>
        public static int HardnessBonus(DepotRobot robot, int depotLevel) =>
            robot != DepotRobot.Sweeper && depotLevel >= 1 ? 1 : 0;

        /// <summary>With a depot a finished robot returns by itself and waits to be moved; without one it waits on site.</summary>
        public static bool ReturnsWhenFinished(int depotLevel) => depotLevel >= 0;

        /// <summary>The depot level of a ledger: highest level of its depots, -1 without one.</summary>
        public static int LevelOf(BuildingLedger ledger) => ledger != null ? ledger.HighestLevel(BuildingKind.Depot) : -1;
    }
}
