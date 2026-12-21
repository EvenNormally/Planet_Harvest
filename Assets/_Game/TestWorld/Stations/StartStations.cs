namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>11: start and signpost. The list of all stations with their lamps is the window (F8).</summary>
    internal sealed class StartStation : TestStation
    {
        public StartStation() : base("11") { }

        internal override void Collect(StationReport report)
        {
            int wrong = 0, running = 0, built = 0;
            foreach (var station in World.Stations)
            {
                if (station == this || station.Reserved || !station.Built) continue;
                built++;
                if (station.Report.State == StationState.Wrong) wrong++;
                else if (station.Report.State == StationState.Running) running++;
            }
            report.Info("testworld.row.stations", built);
            report.Info("testworld.row.runningStations", running);
            report.Info("testworld.row.wrongStations", wrong);
        }
    }
}
