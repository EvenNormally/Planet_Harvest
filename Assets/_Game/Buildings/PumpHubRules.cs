using System;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Pump hub (plan §4): every pump of the planet delivers 1.5 times its rate with a working hub of level 1 and 2.5
    /// times with level 2 (the shore pump: 40 → 60 → 100 m³/min, the former intervals of 1.5 → 1.0 → 0.6 s). The
    /// registry reads the level whenever a hub is built, upgraded, moved, paused or removed.
    /// </summary>
    public static class PumpHubRules
    {
        private static readonly float[] Factors = { 1.5f, 2.5f };

        /// <summary>Rate factor for the highest working hub level (-1 = no hub = 1).</summary>
        public static float Factor(int hubLevel) => hubLevel < 0 ? 1 : Factors[Math.Min(hubLevel, Factors.Length - 1)];

        /// <summary>The hub level of a ledger: highest level of its pump hubs, -1 without one (paused hubs do not count).</summary>
        public static int LevelOf(BuildingLedger ledger)
        {
            if (ledger == null) return -1;
            int level = -1;
            for (int i = 0; i < ledger.Count; i++)
            {
                var building = ledger[i];
                if (building.Kind == BuildingKind.PumpHub && !building.Paused) level = Math.Max(level, building.Level);
            }
            return level;
        }
    }
}
