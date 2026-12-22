using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.TestWorld
{
    /// <summary>
    /// Runs the stations of the test world (<see cref="TestGround"/> ticks it): unlocks everything through the developer
    /// cheats, builds one station per frame through the real host calls, measures them in turn, resets single stations and
    /// takes the player there. A guest builds nothing and only reads: signs, measurements and teleports work there too.
    /// </summary>
    public sealed class TestWorldDirector
    {
        /// <summary>One station is measured per interval, so a refresh never costs a whole frame.</summary>
        private const float MeasureInterval = .05f;

        private readonly StationKit kit;
        private readonly List<TestStation> stations = new List<TestStation>();
        private readonly List<TestSign> signs = new List<TestSign>();
        private readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        private int next, measured;
        private float wait;

        public EarthMining Miner { get; }
        public bool Guest { get; }
        /// <summary>The loaded planet is the test world; on another planet there is no ground for the stations.</summary>
        public bool OnTestWorld { get; }
        public IReadOnlyList<TestStation> Stations => stations;
        public IReadOnlyList<TestSign> Signs => signs;
        /// <summary>Every station stands (those on demand excepted).</summary>
        public bool Built => next >= stations.Count;
        public int BuiltCount => next;
        public float SetupSeconds { get; private set; }
        /// <summary>Refused unlocks; the refusals of a station are in <see cref="TestStation.Notes"/>.</summary>
        public List<string> Notes { get; } = new List<string>();
        public TestWorldLedger Ledger { get; } = new TestWorldLedger();
        /// <summary>Frame times and system times since the last restart.</summary>
        public TestWorldMeter Meter { get; }
        internal StationKit Kit => kit;

        internal TestWorldDirector(EarthMining miner)
        {
            Miner = miner;
            kit = new StationKit(miner);
            Meter = new TestWorldMeter(miner);
            Guest = miner.Crew != null && miner.Crew.IsGuest;
            OnTestWorld = TestWorldGenerator.Is(miner.Planet.Earth);
            clock.Start();
            if (!OnTestWorld)
            {
                Notes.Add("Der geladene Planet ist nicht die Testwelt: keine Stationen");
                return;
            }
            foreach (var station in TestWorldCatalog.Create())
            {
                station.World = this;
                station.Kit = kit;
                stations.Add(station);
                signs.Add(TestSign.Create(station, kit));
            }
            if (Guest)
            {
                foreach (var station in stations) station.Built = !station.OnDemand;
                next = stations.Count;
                return;
            }
            DeveloperMode.Tainted = true;
            Unlock();
            Rebase();
            miner.Planet.CellMined += CountMined;
        }

        /// <summary>Mined cells go to the station whose machines dug them; those of the player go into the backpack.</summary>
        private void CountMined(Vector3Int cell)
        {
            var material = Miner.Planet.Data.OriginalMaterial(cell);
            foreach (var station in stations)
                if (station.Built && station.TakesMined(cell, material)) return;
        }

        public TestStation Find(string id)
        {
            foreach (var station in stations) if (station.Id == id) return station;
            return null;
        }

        // ------------------------------------------------------------------ unlocks

        private void Unlock()
        {
            var freight = kit.Freight;
            var dev = Miner.GetComponent<DeveloperMode>();
            if (!DeveloperMode.Allowed || !dev) { Notes.Add("Entwicklermodus nicht erlaubt: keine Freischaltungen"); return; }
            dev.UnlockBuildings();
            // Robots unlock by contracts too; the giant is not part of the building unlock.
            int needed = 0;
            foreach (var type in StationKit.Fleets) if (Miner.FleetOf(type)) needed = Mathf.Max(needed, Miner.FleetOf(type).Spec.UnlockAfterContracts);
            needed = Mathf.Min(needed, freight.Program.Contracts.Count);
            if (needed > freight.CompletedContracts && !dev.SetCampaignStage(needed)) Notes.Add($"Kampagnenstufe {needed} abgelehnt");
            foreach (var spec in freight.Program.Materials) freight.Unlocks.Unlock(spec.Id);
            if (!dev.SetCredits(1000000000L)) Notes.Add("Credits abgelehnt");
            for (int v = 0; v < VehicleBay.Count; v++)
                if (!dev.UnlockVehicle((VehicleKind)v)) Notes.Add($"Fahrzeug {(VehicleKind)v} abgelehnt");
            for (int t = 1; t < MiningTools.Count; t++) dev.SetToolOwned((MiningTool)t, true);
            var catalog = Miner.Equipment.UpgradeCatalog;
            for (int a = 0; a < UpgradeCatalog.AxisCount; a++) dev.SetUpgradeLevel((UpgradeAxis)a, catalog.MaxLevel((UpgradeAxis)a));
            dev.GrantAllSkills();
            var beams = kit.Beams;
            for (int i = 0; i < BeamTiers.Highest && beams.License < BeamTiers.Highest; i++)
                if (!beams.TryBuyLicense(freight, out string reason)) { Notes.Add("Strahllizenz: " + reason); break; }
            beams.BuildTier = beams.License;
        }

        // ------------------------------------------------------------------ running

        private static readonly Unity.Profiling.ProfilerMarker StationsMarker = new Unity.Profiling.ProfilerMarker("PH.TestStations"),
            MeasureMarker = new Unity.Profiling.ProfilerMarker("PH.TestMeasure");

        internal void Tick(float seconds)
        {
            if (!Built)
            {
                var station = stations[next++];
                if (!station.OnDemand) Build(station);
                if (!Built) return;
                SetupSeconds = clock.ElapsedMilliseconds / 1000f;
                Meter.Restart();
                Debug.Log("[Testwelt] " + Summary());
                return;
            }
            Meter.Tick(Time.unscaledDeltaTime);
            using (StationsMarker.Auto())
            {
                if (!Guest) foreach (var station in stations) if (station.Built) station.Tick(seconds);
                StepWatch(seconds);
            }
            wait -= seconds;
            if (wait > 0 || stations.Count == 0) return;
            wait = MeasureInterval;
            measured = (measured + 1) % stations.Count;
            using (MeasureMarker.Auto())
            {
                Measure(stations[measured]);
                signs[measured].Refresh();
            }
        }

        /// <summary>Refills the report of a station right now.</summary>
        public StationReport Measure(TestStation station)
        {
            station.Report.Clear();
            station.Report.Observer = Guest;
            if (station.Built && !station.Reserved) station.Collect(station.Report);
            return station.Report;
        }

        private void Build(TestStation station)
        {
            station.Notes.Clear();
            station.Audit.Clear();
            kit.Notes = station.Notes;
            Load(station);
            FoundSites();
            try { station.OnBuild(); }
            catch (Exception e)
            {
                station.Notes.Add("Aufbau abgebrochen: " + e.GetType().Name + " · " + e.Message);
                Debug.LogException(e);
            }
            station.Built = true;
            DeveloperMode.Tainted = true;
        }

        /// <summary>The planned building grids; a grid goes with its last building, so this runs before every build.</summary>
        private void FoundSites()
        {
            foreach (var at in TestWorldLayout.Sites)
            {
                Vector3 n = TestWorldLayout.Direction(at.x, at.y);
                Miner.Sites.Found(n * kit.Planet.Earth.SurfaceRadius(n), TestWorldLayout.North, out _);
            }
        }

        /// <summary>Places are checked against colliders: the ground of the plots has to be meshed first.</summary>
        private void Load(TestStation station)
        {
            foreach (var plot in station.Plots)
            {
                Vector3 n = TestWorldLayout.Direction(plot);
                Miner.Planet.EnsureLoadedAround(kit.World(n * kit.Planet.Earth.SurfaceRadius(n)), plot.Radius + 6);
            }
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------ commands of the window (host only, except the teleport)

        /// <summary>Clears the plots of a station, puts the ground back and builds it again.</summary>
        public bool Reset(TestStation station) => Unload(station) && Rebuild(station);

        public bool Rebuild(TestStation station)
        {
            if (Guest || station.Built || !Built) return false;
            Build(station);
            Measure(station);
            Resend();
            return true;
        }

        /// <summary>Takes a station down (its masts and buildings are free for others then).</summary>
        public bool Unload(TestStation station)
        {
            if (Guest || !Built) return false;
            station.Stop();
            station.Notes.Clear();
            kit.Notes = station.Notes;
            Load(station);
            station.OnClear();
            kit.Clear(station.Plots, Ledger);
            station.Audit.Clear();
            station.Built = false;
            Measure(station);
            Resend();
            return true;
        }

        public void ResetAll()
        {
            if (Guest || !Built) return;
            quiet = true;
            try { foreach (var station in stations) if (Unload(station) && !station.OnDemand) Rebuild(station); }
            finally { quiet = false; }
            Resend();
        }

        public void Run(TestStation station, StationScenario scenario)
        {
            if (Guest || !station.Built) return;
            Load(station);
            station.Start(scenario);
        }

        /// <summary>Conjures material into the local backpack, entered into the balance.</summary>
        public bool Give(MaterialId material, int cubicMetres)
        {
            var dev = Miner.GetComponent<DeveloperMode>();
            if (Guest || !dev || !dev.GiveMaterial(material, cubicMetres * StationKit.Unit)) return false;
            Ledger.Conjure(material, cubicMetres * StationKit.Unit);
            return true;
        }

        /// <summary>Every hand tool of the local player at one level (0 = as bought).</summary>
        public void SetToolStage(int stage)
        {
            var levels = new int[MiningTools.Count];
            for (int t = 0; t < levels.Length; t++) levels[t] = Mathf.Clamp(stage, 0, MiningTools.MaxStage);
            Miner.Equipment.Tools.RestoreLevels(levels);
        }

        /// <summary>A full stack of dynamite for the local player.</summary>
        public void RefillDynamite()
        {
            var items = Miner.Equipment.Consumables;
            for (int i = 0; i < Consumables.MaxStack; i++) items.Refund(ConsumableKind.Dynamite);
        }

        // ------------------------------------------------------------------ vehicles

        /// <summary>Puts a vehicle of the crew at its place in the test world, with an empty hold.</summary>
        public void SendHome(VehicleKind kind)
        {
            if (Guest || !OnTestWorld) return;
            var (plot, x, z) = VehicleHomes.Of(kind);
            kit.PutVehicle(kind, kit.At(plot, x, z), kit.Planet.transform.TransformDirection(VehicleHomes.Facing(plot, x, z)), VehicleUpgrades.MaxLevel(kind), Ledger);
        }

        public void SendAllHome()
        {
            for (int v = 0; v < VehicleBay.Count; v++) SendHome((VehicleKind)v);
        }

        /// <summary>Puts a vehicle in front of the local player; false when it would stand in a wall or the player rides.</summary>
        public bool Summon(VehicleKind kind)
        {
            if (Guest || Miner.Riding != null) return false;
            var body = Miner.transform;
            Vector3 up = kit.Up(body.position), ahead = Vector3.ProjectOnPlane(body.forward, up).normalized;
            var foot = VehicleBay.Spec(kind).Footprint;
            Vector3 n = kit.Local(body.position + ahead * (Mathf.Max(foot.x, foot.y) * .5f + 4)).normalized;
            if (!kit.Ground(n, out var ground, out _) || Mathf.Abs(Vector3.Dot(ground - body.position, up)) > 8) return false;
            kit.PutVehicle(kind, ground, Vector3.Cross(kit.Up(ground), ahead), -1, Ledger);
            return true;
        }

        /// <summary>Starts or stops every robot that stands in a station.</summary>
        internal void SwitchRobots(TestStation station, bool run)
        {
            foreach (var type in StationKit.Fleets)
            {
                var fleet = Miner.FleetOf(type);
                for (int i = 0; fleet && i < fleet.Count; i++)
                {
                    var robot = fleet.Robot(i);
                    if (!StationKit.Inside(station.Plots, robot.Stand) || robot.State == Machines.RobotState.Finished) continue;
                    if (robot.State == Machines.RobotState.Stopped == run) Miner.SwitchRobot(type, i, Miner.RiderId);
                }
            }
        }

        private bool quiet;

        /// <summary>Ground put back is not part of the running deltas: guests get the whole state again.</summary>
        private void Resend()
        {
            if (!quiet && Miner.Crew) Miner.Crew.ResendWorld();
        }

        /// <summary>After a load: the parts are there again, the accounts start from what they hold now.</summary>
        internal void Loaded()
        {
            foreach (var station in stations)
            {
                station.Stop();
                station.Audit.BeginCount();
                kit.Count(station.Plots, station.Audit);
                station.Audit.Rebase();
            }
            Rebase();
        }

        /// <summary>Puts the local player a few steps before a station, sign and plot in view.</summary>
        public bool Teleport(TestStation station)
        {
            var plot = station.Place;
            Vector3 n = TestWorldLayout.Point(plot, 0, -plot.Radius + 1), up = TestWorldLayout.Direction(plot);
            Miner.Planet.EnsureLoadedAround(kit.World(n * kit.Planet.Earth.SurfaceRadius(n)), 24);
            Physics.SyncTransforms();
            Vector3 stand = station.StandAt(kit) ?? kit.At(plot, 1.5f, -plot.Radius - 4);
            Vector3 lift = kit.Up(stand);
            Vector3 look = Vector3.ProjectOnPlane(kit.World(up * TestWorldLayout.Radius) - stand, lift);
            if (look.sqrMagnitude < 1e-3f) look = Vector3.ProjectOnPlane(Miner.Planet.transform.forward, lift);
            Miner.Place(Station.CrewLocation.Planet, stand + lift * 1.3f, Quaternion.LookRotation(look.normalized, lift));
            return true;
        }

        // ------------------------------------------------------------------ balance

        /// <summary>Seconds between two running balance checks while <see cref="WatchBalance"/> is on.</summary>
        private const float WatchInterval = 5;
        private readonly LiveLedger live = new LiveLedger();
        private float watchWait;

        /// <summary>
        /// Checks the balance every few seconds and notes in which pools a difference appeared (<see cref="Drifts"/>).
        /// Off by default: a check captures the whole world and would disturb the measured frame times.
        /// </summary>
        public bool WatchBalance { get; set; }
        public List<LiveLedger.Drift> Drifts { get; } = new List<LiveLedger.Drift>();

        private void StepWatch(float seconds)
        {
            if (!WatchBalance || Guest || !OnTestWorld || (watchWait -= seconds) > 0) return;
            // A running excavation holds blasted material until it ends; the full capture would cut it short.
            if (Miner.Excavations && Miner.Excavations.Active > 0) return;
            watchWait = WatchInterval;
            CheckDrift();
        }

        /// <summary>One running check now; the number of materials that drifted since the last one.</summary>
        public int CheckDrift()
        {
            var state = Miner.Crew.Capture(true);
            var mined = Extracted(state);
            var program = kit.Freight.Program;
            return live.Check((m, pool) => program.Contains(m) ? state.Booked(m, pool) : 0,
                m => program.Contains(m) ? Ledger.Expected(m, mined[(int)m]) : 0, Drifts);
        }

        /// <summary>Volume per material missing in the ground, drawn as water or taken from plants.</summary>
        private long[] Extracted(ExpeditionSnapshot state)
        {
            var mined = new long[HarvestInventory.MaterialSlots];
            var data = Miner.Planet.Data;
            foreach (var cell in data.Removed) mined[(int)data.OriginalMaterial(cell)] += StationKit.Unit;
            var water = Miner.Elevator.WaterSettings;
            if (water)
            {
                mined[(int)MaterialId.Water] += WaterWorks.Drawn(state.waterWorks);
                mined[(int)MaterialId.Biomass] += (state.plants != null ? state.plants.Length : 0) * (long)water.BiomassPerPlant * StationKit.Unit;
            }
            return mined;
        }

        /// <summary>Recomputes the balance of the whole world; one entry per material that differs (cm³).</summary>
        public List<(MaterialId material, long difference)> CheckBalance()
        {
            var state = Miner.Crew.Capture(true);
            var mined = Extracted(state);
            var wrong = new List<(MaterialId, long)>();
            foreach (var spec in kit.Freight.Program.Materials)
            {
                long difference = state.Booked(spec.Id) - Ledger.Expected(spec.Id, mined[(int)spec.Id]);
                if (difference != 0) wrong.Add((spec.Id, difference));
            }
            return wrong;
        }

        /// <summary>Takes the present state as correct (start, load, material from the F12 panel).</summary>
        public void Rebase()
        {
            var state = Miner.Crew.Capture(true);
            var mined = Extracted(state);
            var program = kit.Freight.Program;
            Ledger.Rebase(m => program.Contains(m) ? state.Booked(m) : 0, m => program.Contains(m) ? mined[(int)m] : 0);
            live.Restart();
        }

        // ------------------------------------------------------------------ texts for the log

        public int MastCount => kit.Beams.TotalMasts;

        public string Summary()
        {
            var text = new System.Text.StringBuilder();
            text.Append($"{stations.Count} Stationen in {SetupSeconds:F1} s · Gebäude {Miner.Buildings.Ledger.Count} · Ketten {kit.Beams.Lines.Count} · Masten {MastCount}/{StationBudget.MastLimit}");
            foreach (var note in Notes) text.Append("\n! ").Append(note);
            foreach (var station in stations)
                foreach (var note in station.Notes) text.Append("\n! ").Append(station.Id).Append(": ").Append(note);
            return text.ToString();
        }

        internal void Dispose()
        {
            Meter.Spikes.Dispose();
            if (Miner && Miner.Planet) Miner.Planet.CellMined -= CountMined;
            foreach (var sign in signs) if (sign) UnityEngine.Object.Destroy(sign.gameObject);
            signs.Clear();
        }
    }
}
