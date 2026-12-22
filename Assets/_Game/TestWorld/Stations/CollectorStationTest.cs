using PlanetHarvest.Buildings;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>
    /// 39: collection drone stations (ENTSCHEIDUNGEN.md #306, plan scenarios 15 and 16 in one field). Two stations whose
    /// circles overlap; "start" puts a giant robot (two docking places) and an area sweeper (one) beside them with filled
    /// boxes and lets both stations collect from every box. Never more drones at a box than it has places, and boxes,
    /// drones and stores always add up to what was conjured. The robots stay switched off: they only hold the boxes.
    /// </summary>
    internal sealed class CollectorStationTest : TestStation
    {
        private int crowding, collected = -1;

        public CollectorStationTest() : base("39")
        {
            Scenario("start", Start);
            Scenario("stop", () => SwitchOff(true));
        }

        public override StationBudget Budget => new StationBudget().Build(BuildingKind.CollectorStation, 2);

        private Building Station(int index) => Kit.Find(Plots, BuildingKind.CollectorStation, index);

        internal override void OnBuild()
        {
            crowding = 0;
            collected = -1;
            if (Kit.Place(BuildingKind.CollectorStation, Place, -10, -10) == 0) Notes.Add("Sammelstation A abgelehnt: " + Kit.LastReason);
            if (Kit.Place(BuildingKind.CollectorStation, Place, 4, -12) == 0) Notes.Add("Sammelstation B abgelehnt: " + Kit.LastReason);
            Rebase();
        }

        private void Rebase()
        {
            Audit.BeginCount();
            Kit.Count(Plots, Audit);
            Audit.Rebase();
        }

        private void Start()
        {
            SwitchOff(false);
            for (int i = 0; i < 2; i++)
            {
                var station = Station(i);
                if (station != null && !Kit.Buildings.SetConfig(station.Id, CollectorRules.With(station.Config, CollectorRules.ThresholdField, 0)))
                    Notes.Add("Schwelle abgelehnt");
            }
            int giant = Robot(Miner.Fleet), sweeper = Robot(Miner.Sweepers);
            // Placed robots start at once: they only hold the boxes here.
            World.SwitchRobots(this, false);
            if (giant < 0 || sweeper < 0) return;
            Feed(Miner.Fleet.Robot(giant).Hopper, MaterialId.IronOre, 300);
            Feed(Miner.Sweepers.Robot(sweeper).Hopper, MaterialId.Stone, 60);
            collected = 0;
        }

        /// <summary>The robot of a fleet in this field, placed when there is none yet (index, -1 when refused).</summary>
        private int Robot(MiningRobotFleet fleet)
        {
            for (int i = 0; fleet && i < fleet.Count; i++)
                if (StationKit.Inside(Plots, fleet.Robot(i).Stand)) return i;
            return fleet == Miner.Fleet ? Kit.Robot(fleet, Place, 0, 12, 8, 16) : Kit.Robot(fleet, Place, 14, -2, 4, 4);
        }

        internal override bool TakesMined(Vector3Int cell, MaterialId material)
        {
            if (!Kit.InRobotZone(Plots, cell)) return false;
            Audit.Feed(material, StationKit.Unit);
            return true;
        }

        private void SwitchOff(bool off)
        {
            for (int i = 0; i < 2; i++)
                if (Station(i) is Building station) Kit.Buildings.SetSwitchedOff(station.Id, off);
        }

        internal override void OnTick(float seconds)
        {
            if (collected < 0) return;
            crowding = Mathf.Max(crowding, CrateClaims.Crowding(Kit.Buildings.Collectors, Miner.Buildings.Crates));
        }

        internal override void Collect(StationReport report)
        {
            Building a = Station(0), b = Station(1);
            report.Compare("testworld.row.collectorsStand", 2, (a != null ? 1 : 0) + (b != null ? 1 : 0), StationUnit.None);
            Audit.BeginCount();
            Kit.Count(Plots, Audit);
            Audit.Report(report, "testworld.row.balance");
            if (a == null || b == null) return;
            int shared = 0;
            var crates = Miner.Buildings.Crates;
            Vector3? padA = Miner.Buildings.PadOf(a.Id), padB = Miner.Buildings.PadOf(b.Id);
            for (int i = 0; padA.HasValue && padB.HasValue && i < crates.Count; i++)
                if (CollectorRules.InReach(padA.Value, crates[i], CollectorRules.Radius(a.Config, a.Level)) &&
                    CollectorRules.InReach(padB.Value, crates[i], CollectorRules.Radius(b.Config, b.Level)))
                    shared++;
            report.Info("testworld.row.sharedCrates", shared);
            report.Info("testworld.row.dronesAway", CollectorRules.Away(Kit.Buildings.Collectors, a.Id) + CollectorRules.Away(Kit.Buildings.Collectors, b.Id));
            report.Info("testworld.row.collectorA", Metres(a.Content.Amount), StationUnit.CubicMetres);
            report.Info("testworld.row.collectorB", Metres(b.Content.Amount), StationUnit.CubicMetres);
            if (collected >= 0) report.Compare("testworld.row.crowding", 0, crowding > 1 ? crowding - 1 : 0, StationUnit.None);
        }
    }
}
