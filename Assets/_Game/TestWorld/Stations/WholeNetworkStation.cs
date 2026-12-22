using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>
    /// 82: the whole network (plan LOGISTIKNETZ 16.1, ENTSCHEIDUNGEN.md #307). A collection drone station empties an area
    /// sweeper's box, a cargo dock unloads a hauler, both feed a merger; its mixed trunk branches at a junction mast (one share
    /// straight into store B) and ends in a sorter: iron into store A, the rest into store B, which a consumer keeps emptying (it
    /// stands for the ports, which lie too far away). Runs for the endurance test and the save and late-join checks;
    /// boxes, drones, dock, chains, loop, stores and what was taken away always add up. Built on demand: with every other
    /// station standing the test world would need a ninth sorter; unload 4C first (it frees its sorter).
    /// </summary>
    internal sealed class WholeNetworkStation : DriveStation
    {
        private const VehicleKind Hauler = VehicleKind.HoverHauler;
        /// <summary>
        /// One hauler load of iron ore (m³): the trunk is mixed by the sweeper's stone and soil from the drones, and the dock
        /// does not first hand out a second material before the iron (which made the start a matter of timing).
        /// </summary>
        private const double Load = 400;
        private bool running;
        private double consumed;
        private long lastFlow;
        private float stalled;

        public WholeNetworkStation() : base("82")
        {
            Scenario("start", Start);
            Scenario("stop", Stop);
        }

        public override bool OnDemand => true;

        public override StationBudget Budget => new StationBudget().Beam(5, 13).Build(BuildingKind.CollectorStation).Build(BuildingKind.CargoDock)
            .Build(BuildingKind.Merger).Build(BuildingKind.Sorter).Build(BuildingKind.Buffer, 2);

        private Building Find(BuildingKind kind, int index = 0) => Kit.Find(Plots, kind, index);

        internal override void OnBuild()
        {
            running = false;
            consumed = 0;
            int collector = Kit.Place(BuildingKind.CollectorStation, Place, -12, 10);
            int dock = Kit.Place(BuildingKind.CargoDock, Place, 9, 9);
            int merger = Kit.Place(BuildingKind.Merger, Place, 0, 0);
            int sorter = Kit.Place(BuildingKind.Sorter, Place, 0, -13);
            int storeA = Kit.Place(BuildingKind.Buffer, Place, -12, -8), storeB = Kit.Place(BuildingKind.Buffer, Place, 12, -8);
            if (collector <= 0 || dock <= 0 || merger <= 0 || sorter <= 0 || storeA <= 0 || storeB <= 0)
            {
                Notes.Add("Gebäude abgelehnt: " + Kit.LastReason);
                return;
            }
            // Store B takes the branch and the sorter's rest: two inlets from level II.
            if (!Kit.Upgrade(storeB, 1)) Notes.Add("Lager B: " + Kit.LastReason);
            var rules = SorterRules.With(null, 0, SorterMode.Filter, SorterRules.Bit(MaterialId.IronOre), 1);
            rules = SorterRules.With(rules, 1, SorterMode.Rest, 0, 1);
            if (!Kit.Buildings.SetConfig(sorter, rules)) Notes.Add("Sortierer: Regeln abgelehnt");
            if (!Kit.Buildings.SetConfig(collector, CollectorRules.With(null, CollectorRules.ThresholdField, 20))) Notes.Add("Sammelstation: Schwelle abgelehnt");
            Kit.ChainFrom("Sammelstation → Zusammenführer", collector, 0, 0, merger, BeamTiers.MkIII, 3);
            // The pad lies left of the dock: its chain goes round the right side.
            Kit.ChainFrom("Frachtdock → Zusammenführer", dock, 0, 0, merger, BeamTiers.MkIII, 3, false, At(16, 2), At(7, -2));
            // A zigzag in Mk II (12 m): its second mast does not reach the sorter yet, so the branch may leave there.
            var trunk = Kit.ChainFrom("Hauptleitung", merger, 0, 0, sorter, BeamTiers.MkII, 3, false, At(9, -3), At(-6, -8));
            Kit.Branch("Abzweig → Lager B", trunk, 1, At(15, -4), storeB, BeamTiers.MkII);
            Kit.ChainFrom("Sortierer A → Lager A", sorter, 0, 0, storeA, BeamTiers.MkIII, 3);
            Kit.ChainFrom("Sortierer B → Lager B", sorter, 1, 0, storeB, BeamTiers.MkIII, 3);
            Rebase();
        }

        private void Rebase()
        {
            Audit.BeginCount();
            Count();
            Audit.Rebase();
            consumed = 0;
        }

        /// <summary>Everything the station holds, the hauler's hold and what the consumer took.</summary>
        private void Count()
        {
            Kit.Count(Plots, Audit);
            Audit.Count(Bay.Cargo(Hauler));
        }

        private void Start()
        {
            var dock = Find(BuildingKind.CargoDock);
            if (dock == null) return;
            // The sweeper digs for real: what it cuts is fed in by TakesMined.
            int sweeper = -1;
            for (int i = 0; i < Miner.Sweepers.Count; i++) if (StationKit.Inside(Plots, Miner.Sweepers.Robot(i).Stand)) sweeper = i;
            if (sweeper < 0) sweeper = Kit.Robot(Miner.Sweepers, Place, -14, 2, 4, 4);
            if (sweeper < 0) return;
            World.SwitchRobots(this, true);
            if (!Miner.Buildings.TryPadCentre(dock.Id, out var pad)) { Notes.Add("Standfläche fehlt"); return; }
            Vector2 at = TestWorldLayout.Local(Place, pad);
            Put(Hauler, at.x, at.y, 90);
            // Putting the hauler books its old hold away: count again from here.
            Rebase();
            Feed(Bay.Cargo(Hauler), MaterialId.IronOre, Load);
            if (!Miner.Buildings.TryDocked(dock, out var kind) || kind != Hauler) Notes.Add("Transporter steht nicht auf der Standfläche");
            running = true;
            stalled = 0;
        }

        private void Stop()
        {
            running = false;
            World.SwitchRobots(this, false);
        }

        internal override bool TakesMined(Vector3Int cell, MaterialId material)
        {
            if (!Kit.InRobotZone(Plots, cell)) return false;
            Audit.Feed(material, StationKit.Unit);
            return true;
        }

        /// <summary>
        /// Store B emptied by the consumer, store A by a second one once it is three quarters full; an empty hauler on an
        /// empty dock gets the next load, as a player would bring it. A flow that stops for long is a stall.
        /// </summary>
        internal override void OnTick(float seconds)
        {
            if (!running) return;
            Consume(Find(BuildingKind.Buffer, 1), 0);
            Consume(Find(BuildingKind.Buffer, 0), 3 * (Find(BuildingKind.Buffer, 0)?.Content.Capacity ?? 0) / 4);
            var dock = Find(BuildingKind.CargoDock);
            var hold = Bay.Cargo(Hauler);
            if (dock != null && hold.Amount == 0 && dock.Content.Amount == 0)
            {
                Feed(hold, MaterialId.IronOre, Load);
            }
            long flow = Flow();
            if (flow != lastFlow) { lastFlow = flow; stalled = 0; }
            else stalled += seconds;
        }

        /// <summary>What the trunk delivered so far (it keeps rising while the network runs).</summary>
        /// <summary>Takes everything out of <paramref name="store"/> once it holds more than <paramref name="above"/>.</summary>
        private void Consume(Building store, long above)
        {
            if (store == null || store.Content.Amount <= above) return;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                long amount = store.Content.AmountOf((MaterialId)m);
                if (amount <= 0) continue;
                Audit.Feed((MaterialId)m, -amount);
                World.Ledger.Discard((MaterialId)m, amount);
                consumed += Metres(amount);
            }
            store.Content.Empty();
        }

        private long Flow()
        {
            var sorter = Find(BuildingKind.Sorter);
            if (sorter == null) return 0;
            long sum = 0;
            foreach (var line in Kit.Beams.Lines) if (line.EndpointId == sorter.Id) sum += line.Chain.Delivered;
            return sum;
        }


        internal override void Collect(StationReport report)
        {
            var collector = Find(BuildingKind.CollectorStation);
            var dock = Find(BuildingKind.CargoDock);
            var sorter = Find(BuildingKind.Sorter);
            Building storeA = Find(BuildingKind.Buffer, 0);
            report.Check("testworld.row.networkStands", collector != null && dock != null && Find(BuildingKind.Merger) != null && sorter != null &&
                                                        storeA != null && Find(BuildingKind.Buffer, 1) != null);
            int connected = 0, owned = 0;
            foreach (var line in Kit.Beams.Lines)
            {
                if (!Kit.Owns(Plots, line)) continue;
                owned++;
                if (Kit.Beams.IsConnected(line)) connected++;
            }
            report.Compare("testworld.row.chainsConnected", 7, connected, StationUnit.None);
            report.Info("testworld.row.chainsOwned", owned);
            JunctionMast junction = null;
            foreach (var other in Kit.Beams.Junctions) if (TestWorldLayout.Contains(Place, other.Local)) junction = other;
            report.Check("testworld.row.junction", junction != null && junction.ArrivingLines.Count == 1 && junction.LeavingLines.Count == 2);
            if (storeA != null)
            {
                long foreign = storeA.Content.Amount - storeA.Content.AmountOf(MaterialId.IronOre);
                report.Compare("testworld.row.foreign", 0, Metres(foreign));
                report.Info("testworld.row.inStore", Metres(storeA.Content.Amount), StationUnit.CubicMetres);
            }
            report.Info("testworld.row.consumed", consumed, StationUnit.CubicMetres);
            report.Info("testworld.row.trunkDelivered", Metres(Flow()), StationUnit.CubicMetres);
            report.Info("testworld.row.stalled", running ? stalled : 0);
            if (collector != null) report.Info("testworld.row.dronesAway", CollectorRules.Away(Kit.Buildings.Collectors, collector.Id));
            report.Info("testworld.row.inHold", Metres(Bay.Cargo(Hauler).Amount), StationUnit.CubicMetres);
            Audit.BeginCount();
            Count();
            Audit.Report(report, "testworld.row.balance");
        }
    }
}
