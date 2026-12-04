using System;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Pump hub (plan §4): the pump's interval drops from its base (1.5 s, 40 m³/min) to 1.0 s (60 m³/min) with a hub of
    /// level 1 and 0.6 s (100 m³/min) with level 2. Never slower than the base. The scene applies the result with
    /// <c>PumpStation.ApplyPumpHub</c> whenever the highest hub level changes (build, upgrade, removal, load).
    /// </summary>
    public static class PumpHubRules
    {
        private static readonly float[] Seconds = { 1.0f, 0.6f };

        /// <summary>Pump interval for the highest hub level (-1 = no hub) and the pump's base interval.</summary>
        public static float Interval(int hubLevel, float baseSeconds)
        {
            if (hubLevel < 0) return baseSeconds;
            float hub = Seconds[Math.Min(hubLevel, Seconds.Length - 1)];
            return Math.Min(baseSeconds, hub);
        }

        /// <summary>Pumped m³ per minute at an interval (one cubic metre per pump stroke).</summary>
        public static float CubicMetresPerMinute(float intervalSeconds) => intervalSeconds > 0 ? 60f / intervalSeconds : 0;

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
