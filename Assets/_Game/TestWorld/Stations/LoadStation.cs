using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>
    /// 111: load. Each scenario adds one kind of work on top of the running test world (the other stations keep working) and
    /// starts the measurement again; "all" runs them together with a guest. The field works until it is stopped or reset.
    /// </summary>
    internal sealed class LoadStation : DigStation
    {
        [Flags]
        private enum Work { None = 0, Robots = 1, Chains = 2, Vehicles = 4, Terrain = 8, Guest = 16, All = Robots | Chains | Vehicles | Terrain | Guest }

        private const int GuestPort = 24798;
        private const float CraterEvery = .5f, ServeEvery = 2, RefillEvery = 10;
        /// <summary>Giants on the field; the sixth of the game stands at station 36.</summary>
        private static readonly Vector2[] Giants = { new Vector2(-20, 4), new Vector2(0, 4), new Vector2(20, 4), new Vector2(-11, 24), new Vector2(11, 24) };
        private static readonly Vector2[] Hoppers = { new Vector2(12, -28), new Vector2(14, -22), new Vector2(20, -16), new Vector2(-4, -10) };
        private static readonly float[] CraterZ = { -14, -7, 0, 7, 14 };

        private Work work;
        private float untilCrater, untilServe, untilRefill;
        private int crater, craters;
        private GuestProbe guest;

        public LoadStation() : base("111")
        {
            Scenario("robots", () => Begin(Work.Robots));
            Scenario("chains", () => Begin(Work.Chains));
            Scenario("vehicles", () => Begin(Work.Vehicles));
            Scenario("terrain", () => Begin(Work.Terrain));
            Scenario("all", () => Begin(Work.All));
            Scenario("stop", End);
        }

        internal override void OnBuild() => work = Work.None;

        internal override void OnClear() => End();

        private void Begin(Work wanted)
        {
            End();
            Notes.Clear();
            // Always from an empty field: the measured values can be compared.
            Kit.Clear(Plots, World.Ledger);
            work = wanted;
            crater = craters = 0;
            untilCrater = untilServe = untilRefill = 0;
            if ((work & Work.Robots) != 0) PlaceRobots();
            if ((work & Work.Chains) != 0) PlaceChains();
            if ((work & Work.Guest) != 0 && !Miner.Crew.Hosting)
            {
                Miner.Crew.Host(GuestPort);
                if (Miner.Crew.Hosting)
                {
                    guest = new GuestProbe(Kit.Planet, "testwelt-last", Kit.Miner.Beams.Settings);
                    guest.Join(GuestPort);
                }
                else Notes.Add("Port " + GuestPort + " ist belegt");
            }
            World.Meter.Restart();
        }

        private void End()
        {
            work = Work.None;
            if (guest == null) return;
            guest.Dispose();
            guest = null;
            Miner.Crew.StopSession();
        }

        private void PlaceRobots()
        {
            foreach (var at in Giants) Kit.Robot(Miner.Fleet, Place, at.x, at.y, 8, 16);
            World.SwitchRobots(this, true);
        }

        /// <summary>One more merger takes four more chains.</summary>
        private void PlaceChains()
        {
            // Only the left edge of the field lies inside a building grid.
            int merger = Kit.Place(BuildingKind.Merger, Place, -24, -14);
            for (int i = 0; i < Hoppers.Length && merger > 0; i++)
                Kit.Chain("Last " + (i + 1), At(Hoppers[i].x, Hoppers[i].y), 0, merger, tier: BeamTiers.MkII);
        }

        internal override void OnTick(float seconds)
        {
            guest?.Tick();
            if (work == Work.None) return;
            if ((work & Work.Terrain) != 0 && (untilCrater -= seconds) <= 0) Crater();
            if ((untilServe -= seconds) <= 0) Serve();
            if ((untilRefill -= seconds) <= 0) Refill();
        }

        /// <summary>One crater after another at the right edge of the field; an old one is filled again first.</summary>
        private void Crater()
        {
            untilCrater = CraterEvery;
            float x = 31, z = CraterZ[crater % CraterZ.Length];
            crater++;
            craters++;
            Kit.Planet.RestoreColumn(TestWorldLayout.Point(Place, x, z), 4, World.Ledger.Restore);
            Dig(ExcavationShape.Sphere(Local(x, 0, z), 3));
        }

        /// <summary>Nobody carries anything away here: full boxes and the merger are emptied into the account.</summary>
        private void Serve()
        {
            untilServe = ServeEvery;
            for (int i = 0; i < Miner.Fleet.Count; i++)
                if (StationKit.Inside(Plots, Miner.Fleet.Robot(i).Stand)) Empty(Miner.Fleet.Robot(i).Hopper);
            var merger = Kit.Find(Plots, BuildingKind.Merger);
            if (merger != null) Empty(merger.Content);
            if ((work & Work.Chains) == 0) return;
            foreach (var line in Kit.Beams.Lines)
                if (Kit.Owns(Plots, line)) Feed(line, MaterialId.Stone, 40);
        }

        private void Empty(HarvestInventory store)
        {
            if (store.Amount <= 0) return;
            World.Ledger.Discard(store);
            store.Empty();
        }

        /// <summary>The chains of the other stations get new material and the vehicles dig their field again.</summary>
        private void Refill()
        {
            untilRefill = RefillEvery;
            foreach (var station in World.Stations)
            {
                if (station == this || !station.Built || station.Busy) continue;
                foreach (var scenario in station.Scenarios)
                    if ((work & Work.Chains) != 0 && scenario.Key.EndsWith(".refill", StringComparison.Ordinal) ||
                        (work & Work.Vehicles) != 0 && (scenario.Key == "testworld.scenario.25.together" || scenario.Key == "testworld.scenario.28.maw"))
                        World.Run(station, scenario);
            }
        }

        internal override void Collect(StationReport report)
        {
            if (work == Work.None) return;
            int robots = 0;
            for (int i = 0; i < Miner.Fleet.Count; i++) if (StationKit.Inside(Plots, Miner.Fleet.Robot(i).Stand)) robots++;
            if ((work & Work.Robots) != 0) report.Compare("testworld.row.giants", Giants.Length, robots, StationUnit.None);
            if ((work & Work.Chains) != 0) 
            {
                int chains = 0;
                foreach (var line in Kit.Beams.Lines) if (Kit.Owns(Plots, line)) chains++;
                report.Compare("testworld.row.loadChains", Hoppers.Length, chains, StationUnit.None);
                report.Info("testworld.row.masts", World.MastCount);
            }
            if ((work & Work.Terrain) != 0) report.Info("testworld.row.craters", craters);
            if ((work & Work.Guest) != 0) report.Info("testworld.row.guests", Miner.Crew.GuestCount);
        }
    }
}
