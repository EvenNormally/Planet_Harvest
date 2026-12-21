using System;
using System.Collections;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.TestWorld
{
    /// <summary>A prepared situation of a station, started from the window. The key ends in ".tip" for its explanation.</summary>
    public sealed class StationScenario
    {
        private readonly Action once;
        private readonly Func<IEnumerator> steps;
        public string Key { get; }

        internal StationScenario(string key, Action run) { Key = key; once = run; }
        /// <summary>A scenario that runs over several frames (one step per frame, nested waits are not supported).</summary>
        internal StationScenario(string key, Func<IEnumerator> run) { Key = key; steps = run; }

        internal IEnumerator Start()
        {
            if (steps != null) return steps();
            once();
            return null;
        }
    }

    /// <summary>
    /// One numbered station of the test world: builds itself with the game's own host calls in its plots, measures expected
    /// against actual values and can be cleared and rebuilt alone. A new mechanic is a new subclass, a plot in
    /// <see cref="TestWorldLayout"/>, a line in <see cref="TestWorldCatalog"/> and its texts (<c>testworld.station.&lt;id&gt;</c>).
    /// Its parts are found by their place in the plots, never by kept references: they survive a load that way.
    /// </summary>
    public abstract class TestStation
    {
        private readonly List<StationScenario> scenarios = new List<StationScenario>();
        private readonly List<TestPlot> plots = new List<TestPlot>();
        private IEnumerator running;

        public string Id { get; }
        /// <summary>Number of the section of the test plan this station belongs to ("4" for 41 to 4B).</summary>
        public TestZone Zone { get; }
        /// <summary>Own plots; empty for a station that uses the ground of another one (<see cref="Place"/>).</summary>
        public IReadOnlyList<TestPlot> Plots => plots;
        /// <summary>Where the sign stands and a teleport leads.</summary>
        public TestPlot Place { get; }
        public string NameKey { get; }
        public string TipKey { get; }
        /// <summary>The game has no such mechanic yet: the plot is kept free and says so.</summary>
        public virtual bool Reserved => false;
        /// <summary>Built only on demand (load scenarios).</summary>
        public virtual bool OnDemand => false;
        public virtual StationBudget Budget => StationBudget.None;

        public bool Built { get; internal set; }
        /// <summary>Refusals while building or in a scenario (developer text, also in the log).</summary>
        public List<string> Notes { get; } = new List<string>();
        public StationReport Report { get; } = new StationReport();
        public StationAudit Audit { get; } = new StationAudit();
        public IReadOnlyList<StationScenario> Scenarios => scenarios;
        /// <summary>A scenario of several steps is still running.</summary>
        public bool Busy => running != null;

        internal TestWorldDirector World;
        internal StationKit Kit;
        internal EarthMining Miner => Kit.Miner;

        protected TestStation(string id, string place = null)
        {
            Id = id;
            NameKey = "testworld.station." + id;
            TipKey = NameKey + ".tip";
            foreach (var plot in TestWorldLayout.Plots) if (plot.Station == id) plots.Add(plot);
            Place = plots.Count > 0 && place == null ? plots[0] : TestWorldLayout.Plot(place ?? id);
            Zone = Place.Zone;
        }

        protected void Scenario(string name, Action run) => scenarios.Add(new StationScenario("testworld.scenario." + Id + "." + name, run));
        protected void Scenario(string name, Func<IEnumerator> run) => scenarios.Add(new StationScenario("testworld.scenario." + Id + "." + name, run));

        /// <summary>A cell was mined anywhere: true if the station keeps an account of it (its machines dug there).</summary>
        internal virtual bool TakesMined(Vector3Int cell, MaterialId material) => false;

        /// <summary>Host only: places everything of the station; refusals go to <see cref="Notes"/>.</summary>
        internal virtual void OnBuild() { }
        /// <summary>Host only, before the plots are cleared: puts back what does not stand in them (vehicles).</summary>
        internal virtual void OnClear() { }
        /// <summary>Host only, every frame while the station stands.</summary>
        internal virtual void OnTick(float seconds) { }
        /// <summary>Writes the measured lines; runs for a guest too, so it only reads.</summary>
        internal virtual void Collect(StationReport report) { }

        /// <summary>World ground point a teleport leads to; null = the edge of the plot in front of the sign.</summary>
        internal virtual Vector3? StandAt(StationKit kit) => null;

        internal void Start(StationScenario scenario)
        {
            Kit.Notes = Notes;
            running = scenario.Start();
        }

        internal void Tick(float seconds)
        {
            Kit.Notes = Notes;
            if (running != null && !running.MoveNext()) running = null;
            OnTick(seconds);
        }

        internal void Stop() => running = null;

        // ------------------------------------------------------------------ helpers for the subclasses

        /// <summary>World ground point in the main plot, x to the right and z away from the elevator.</summary>
        protected Vector3 At(float x, float z) => Kit.At(Place, x, z);

        /// <summary>Conjures material for this station and enters it into its account and the world's.</summary>
        internal long Feed(HarvestInventory store, MaterialId material, double cubicMetres)
        {
            long moved = StationKit.Fill(store, material, (long)(cubicMetres * StationKit.Unit));
            Audit.Feed(material, moved);
            World.Ledger.Conjure(material, moved);
            return moved;
        }

        /// <summary>Fills a chain's hopper (only what its target takes goes in, like a player's load).</summary>
        internal long Feed(BeamLine line, MaterialId material, double cubicMetres) =>
            line == null ? 0 : Feed(line.Chain.Hopper, material, cubicMetres);

        protected static double Metres(long volume) => volume / (double)HarvestInventory.CubicMetre;

        internal static long Stored(Building building, MaterialId material) => building?.Content == null ? 0 : building.Content.AmountOf(material);

        /// <summary>Counts what is left of the conjured material and writes one balance line per material.</summary>
        protected void Balance(StationReport report)
        {
            Audit.BeginCount();
            Kit.Count(plots, Audit);
            Audit.Report(report, "testworld.row.balance");
        }
    }
}
