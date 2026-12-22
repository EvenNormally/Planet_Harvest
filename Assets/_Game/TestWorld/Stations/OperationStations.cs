using System;
using System.Collections;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>A plot kept free for something the game does not have yet; nothing is pretended there.</summary>
    internal sealed class ReservedStation : TestStation
    {
        public ReservedStation(string id) : base(id) { }
        public override bool Reserved => true;
    }

    /// <summary>61: one store through all levels: capacity, partial acceptance, and everything back out again.</summary>
    internal sealed class StoreStation : ChainStation
    {
        private readonly double[] capacity = new double[3];
        private readonly bool[] partial = new bool[3], returned = new bool[3];
        private int measured;

        public StoreStation() : base("61") => Scenario("tour", Tour);
        public override StationBudget Budget => new StationBudget().Build(BuildingKind.Buffer);

        internal override void OnBuild()
        {
            measured = 0;
            int id = Kit.Place(BuildingKind.Buffer, Place, 0, 0);
            Feed(Kit.Buildings.Find(id)?.Content, MaterialId.Stone, 50);
        }

        private void Tour()
        {
            var store = Find(BuildingKind.Buffer);
            if (store == null) return;
            var bin = NewBin();
            int me = Miner.RiderId;
            if (store.Level > 0)
            {
                // The tour starts at the first level again.
                if (!Miner.Buildings.RemoveFor(store.Id, bin, me)) { Notes.Add("Abriss: " + Miner.Buildings.LastReason); return; }
                store = Kit.Buildings.Find(Kit.Place(BuildingKind.Buffer, Place, 0, 0));
                if (store == null) return;
            }
            else Miner.Buildings.TakeFor(store.Id, bin, me);
            World.Ledger.Discard(bin);
            Audit.Clear();
            for (measured = 0; measured < capacity.Length; measured++)
            {
                if (measured > 0 && !Kit.Upgrade(store.Id, 1)) { Notes.Add("Aufwertung: " + Kit.LastReason); break; }
                store = Kit.Buildings.Find(store.Id);
                capacity[measured] = Metres(store.Content.Capacity);
                // Ten cubic metres more than fit, of two materials.
                long room = store.Content.Free, spare = 10 * StationKit.Unit;
                var pack = NewBin();
                pack.TryAdd(MaterialId.Stone, room / 2);
                pack.TryAdd(MaterialId.Soil, room - room / 2 + spare);
                partial[measured] = Miner.Buildings.StoreFor(store.Id, pack, me) && pack.Amount == spare && store.Content.Free == 0;
                returned[measured] = Miner.Buildings.TakeFor(store.Id, pack, me) && pack.Amount == room + spare && store.Content.Amount == 0;
            }
            Feed(store.Content, MaterialId.Stone, 50);
        }

        internal override void Collect(StationReport report)
        {
            var store = Find(BuildingKind.Buffer);
            report.Check("testworld.row.storeStands", store != null);
            if (store == null) return;
            for (int i = 0; i < measured && i < capacity.Length; i++)
            {
                report.Compare("testworld.row.capacity" + (i + 1), Expected[i], capacity[i]);
                report.Check("testworld.row.partial" + (i + 1), partial[i]);
                report.Check("testworld.row.returned" + (i + 1), returned[i]);
            }
            report.Info("testworld.row.inStore", Metres(store.Content.Amount), StationUnit.CubicMetres);
            Balance(report);
        }

        private static readonly double[] Expected = { 400, 1600, 6400 };
    }

    /// <summary>
    /// 62: one store that a chain fills while two chains empty it; hands reach in as well. A robot digs beside it, its box
    /// stays unlinked.
    /// </summary>
    internal sealed class SharedStoreStation : ChainStation
    {
        private int hands = -1;

        public SharedStoreStation() : base("62")
        {
            Scenario("refill", Refill);
            Scenario("hands", Hands);
        }

        public override StationBudget Budget => new StationBudget().Beam(3, 5).Build(BuildingKind.Buffer).Build(BuildingKind.DroneSender, 2);

        internal override bool TakesMined(Vector3Int cell, MaterialId material)
        {
            if (!Kit.InRobotZone(Plots, cell)) return false;
            Audit.Feed(material, StationKit.Unit);
            return true;
        }

        internal override void OnBuild()
        {
            hands = -1;
            int store = Kit.Place(BuildingKind.Buffer, Place, 0, 0);
            // Two senders without a route: plain stores with an inlet.
            int left = Kit.Place(BuildingKind.DroneSender, Place, -9, -7), right = Kit.Place(BuildingKind.DroneSender, Place, 9, -7);
            if (store <= 0) return;
            if (left > 0) Kit.ChainFrom("Lager → Senke links", store, 0, 0, left, BeamTiers.MkII, 3);
            if (right > 0) Kit.ChainFrom("Lager → Senke rechts", store, 0, 0, right, BeamTiers.MkII, 3);
            Into("Kette ins Lager", Kit.Buildings.Find(store), 9, 7);
            Kit.Robot(Miner.Precision, Place, -6, 8, 2, 8);
            World.SwitchRobots(this, true);
            Refill();
        }

        private void Refill() => Feed(Line(9, 7), MaterialId.Stone, 90);

        /// <summary>Twenty times in and out while everything else runs.</summary>
        private IEnumerator Hands()
        {
            hands = 0;
            for (int i = 0; i < 20; i++)
            {
                var store = Find(BuildingKind.Buffer);
                if (store == null) yield break;
                var pack = new HarvestInventory(50 * StationKit.Unit);
                Feed(pack, MaterialId.Quartz, 5);
                if (Miner.Buildings.StoreFor(store.Id, pack, Miner.RiderId)) hands++;
                Miner.Buildings.TakeFor(store.Id, pack, Miner.RiderId);
                // What the hands hold leaves the station.
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++) Audit.Feed((MaterialId)m, -pack.AmountOf((MaterialId)m));
                World.Ledger.Discard(pack);
                yield return null;
            }
        }

        internal override void Collect(StationReport report)
        {
            var store = Find(BuildingKind.Buffer);
            Building a = Find(BuildingKind.DroneSender), b = Find(BuildingKind.DroneSender, 1);
            int outlets = 0;
            if (store != null)
                foreach (var line in Kit.Beams.Lines) if (line.Feeds(new BeamLinkRef(BeamDevice.Building, store.Id, 0))) outlets++;
            report.Compare("testworld.row.takers", 2, outlets, StationUnit.None);
            report.Compare("testworld.row.inputs", 1, store == null ? 0 : Kit.Beams.LinesAtEndpoint(store.Id), StationUnit.None);
            if (store == null || a == null || b == null) return;
            report.Check("testworld.row.bothServed", a.Content.Amount > 0 && b.Content.Amount > 0, true);
            report.Info("testworld.row.inStore", Metres(store.Content.Amount), StationUnit.CubicMetres);
            if (hands >= 0) report.Reach("testworld.row.hands", 20, hands, StationUnit.None);
            Balance(report);
        }
    }

    /// <summary>
    /// 64: the cannon. A material the stage does not need is sold on the spot; a whole stage is loaded, carried up by
    /// the loader arm and fired. Uses the material no other station sends.
    /// </summary>
    internal sealed class ElevatorStation : TestStation
    {
        private readonly long[] baseline = new long[HarvestInventory.MaterialSlots];
        /// <summary>Materials the running scenario handed in (every one is balanced).</summary>
        private readonly System.Collections.Generic.List<MaterialId> handed = new System.Collections.Generic.List<MaterialId>();
        private MaterialId sent;
        private bool started, firing;
        private int stageBefore = -1;
        private long creditsBefore, deliveredBefore;

        public ElevatorStation() : base("64")
        {
            Scenario("sell", Sell);
            Scenario("fire", LoadStage);
        }

        internal override void OnBuild()
        {
            sent = MaterialId.None;
            firing = false;
            stageBefore = -1;
            handed.Clear();
            Audit.Clear();
        }

        /// <summary>Deck, arm, barrel and orbit: a cubic metre is in exactly one of them.</summary>
        private long Everywhere(MaterialId material)
        {
            var freight = Kit.Freight;
            return freight.StageLoad(material) + freight.Chambered(material) + freight.Delivered(material) +
                   (freight.Flying == material && !freight.Returning ? freight.CabinLoad : 0);
        }

        private void Feed(MaterialId material, long volume)
        {
            var pack = new HarvestInventory(long.MaxValue / 4);
            pack.TryAdd(material, volume);
            World.Ledger.Conjure(material, volume);
            Audit.Feed(material, volume);
            long moved = Kit.Freight.Load(pack, material);
            if (moved != volume) Notes.Add($"{material}: nur {Metres(moved):F0} von {Metres(volume):F0} m³ angenommen");
            World.Ledger.Discard(pack);
        }

        /// <summary>The last material of the program that the running stage does not ask for (None: the stage wants them all).</summary>
        private MaterialId Unwanted()
        {
            var freight = Kit.Freight;
            for (int i = freight.Program.Materials.Count - 1; i >= 0; i--)
            {
                var material = freight.Program.Materials[i].Id;
                if (freight.StageRequired(material) == 0) return material;
            }
            return MaterialId.None;
        }

        /// <summary>Hands in 20 m³ of a material the running stage does not ask for: it is sold and counts as delivered at once.</summary>
        private void Sell()
        {
            var material = Unwanted();
            Audit.Clear();
            handed.Clear();
            sent = MaterialId.None;
            if (material == MaterialId.None) { Notes.Add("Die Stufe verlangt jedes Material: nichts zu verkaufen"); return; }
            sent = material;
            handed.Add(material);
            deliveredBefore = Kit.Freight.Delivered(material);
            firing = false;
            stageBefore = -1;
            baseline[(int)material] = Everywhere(material);
            creditsBefore = Kit.Freight.Credits;
            long before = Kit.Freight.SoldVolume;
            Feed(material, 20 * StationKit.Unit);
            started = Kit.Freight.SoldVolume - before == 20 * StationKit.Unit && Kit.Freight.Credits > creditsBefore;
        }

        /// <summary>Fills every container of the running stage; the loader takes them up and the station fires.</summary>
        private void LoadStage()
        {
            var freight = Kit.Freight;
            var contract = freight.Contracts.Current;
            Audit.Clear();
            handed.Clear();
            sent = MaterialId.None;
            if (contract == null) { Notes.Add("Alle Stufen sind geliefert: nichts zu laden"); return; }
            stageBefore = freight.CompletedContracts;
            foreach (var requirement in contract.Requirements)
            {
                baseline[(int)requirement.Material] = Everywhere(requirement.Material);
                handed.Add(requirement.Material);
                long missing = freight.NeededForContract(requirement.Material);
                if (missing > 0) Feed(requirement.Material, missing);
            }
            sent = contract.Requirements[0].Material;
            deliveredBefore = freight.Delivered(sent);
            firing = true;
            started = freight.Flying != MaterialId.None || freight.Queue.Count > 0 || freight.CheckFire() == FireCheck.Ready;
        }

        internal override void OnTick(float seconds)
        {
            if (!firing || Kit.Freight.CheckFire() != FireCheck.Ready) return;
            firing = !Kit.Freight.Fire();
        }

        internal override void Collect(StationReport report)
        {
            var freight = Kit.Freight;
            var contract = freight.Contracts.Current;
            int wanted = contract?.Requirements.Count ?? 0, right = 0;
            for (int i = 0; i < wanted; i++)
            {
                var requirement = contract.Requirements[i];
                if (freight.StageCapacity(requirement.Material) == requirement.Volume) right++;
            }
            report.Compare("testworld.row.containers", wanted, right, StationUnit.None);
            report.Info("testworld.row.cabin", Metres(freight.InFlight), StationUnit.CubicMetres, freight.Flying);
            if (sent == MaterialId.None) return;
            report.Check("testworld.row.shipped", started);
            if (stageBefore >= 0) report.Compare("testworld.row.stageFired", stageBefore + 1, freight.CompletedContracts, StationUnit.None);
            report.Reach("testworld.row.inOrbit", Metres(Audit.Fed(sent)), Metres(freight.Delivered(sent) - deliveredBefore), material: sent);
            Audit.BeginCount();
            foreach (var material in handed) Audit.Count(material, Everywhere(material) - baseline[(int)material]);
            Audit.Report(report, "testworld.row.balance");
        }
    }

    /// <summary>71: a store in the middle of a chain fails (switched off, ground gone) and starts again by itself.</summary>
    internal sealed class FailureStation : ChainStation
    {
        private bool dug;

        public FailureStation() : base("71")
        {
            Scenario("refill", Refill);
            Scenario("off", () => Switch(true));
            Scenario("on", () => Switch(false));
            Scenario("undermine", Undermine);
            Scenario("lower", Lower);
        }

        public override StationBudget Budget => new StationBudget().Beam(2, 3).Build(BuildingKind.Buffer).Build(BuildingKind.Sorter);

        internal override void OnBuild()
        {
            dug = false;
            // The sorter has no outlet in use: it simply keeps what arrives.
            int store = Kit.Place(BuildingKind.Buffer, Place, 0, 2), sorter = Kit.Place(BuildingKind.Sorter, Place, 0, -10);
            Into("Kette ins Lager", Kit.Buildings.Find(store), -9, 6);
            if (store > 0 && sorter > 0) Kit.ChainFrom("Lager → Sortierer", store, 0, 0, sorter, BeamTiers.MkII, 3);
            Refill();
        }

        private void Refill() => Feed(Line(-9, 6), MaterialId.Stone, 50);

        private void Switch(bool off)
        {
            var store = Find(BuildingKind.Buffer);
            if (store != null) Miner.Buildings.SwitchFor(store.Id, off, Miner.RiderId);
        }

        private void Undermine()
        {
            var store = Find(BuildingKind.Buffer);
            if (store == null) return;
            Vector3 foot = Kit.CentreOf(store), up = foot.normalized;
            // A level floor: the store has to find a place to stand on again.
            Dig(ExcavationShape.Box(foot + up, foot - up * 4, 3.6f, Kit.ToElevator(foot).normalized));
            dug = true;
        }

        /// <summary>What a player does then: lowered onto the ground below, the store works again.</summary>
        private void Lower()
        {
            var store = Find(BuildingKind.Buffer);
            if (store == null) return;
            if (!Miner.Buildings.LowerFor(store.Id, Miner.RiderId)) { Notes.Add("Absenken: " + Miner.Buildings.LastReason); return; }
            dug = false;
        }

        internal override void Collect(StationReport report)
        {
            var store = Find(BuildingKind.Buffer);
            var sorter = Find(BuildingKind.Sorter);
            report.Check("testworld.row.connected", store != null && sorter != null && LineFrom(store) != null && Kit.Beams.LineAtEndpoint(store.Id) != null);
            if (store == null || sorter == null) return;
            bool lost = store.Support == SupportState.Lost;
            report.Compare("testworld.row.pausedOnFailure", store.SwitchedOff || lost ? 1 : 0, store.Paused ? 1 : 0, StationUnit.YesNo);
            if (dug) report.Check("testworld.row.supportLost", lost, true);
            else report.Check("testworld.row.supportHolds", !lost, true);
            double fed = Metres(Audit.Fed(MaterialId.Stone)), arrived = Metres(Stored(sorter, MaterialId.Stone));
            if (store.Paused) report.Info("testworld.row.arrived", arrived, StationUnit.CubicMetres, MaterialId.Stone);
            else report.Reach("testworld.row.arrived", Math.Min(fed, SorterRules.StorageCubicMetres), arrived, material: MaterialId.Stone);
            Balance(report);
        }
    }

    /// <summary>
    /// 81: the whole way of the material. A robot digs iron, copper and stone into a store, a sorter splits them: iron by
    /// chain to its port, copper by drones and a chain to its port, the rest over a merger into the tailings store.
    /// </summary>
    internal sealed class WholeChainStation : ChainStation
    {
        public WholeChainStation() : base("81")
        {
            Scenario("shortage", () => World.SwitchRobots(this, false));
            Scenario("surplus", Surplus);
            Scenario("sorterOff", () => Switch(true));
            Scenario("repair", Repair);
        }

        public override StationBudget Budget => new StationBudget().Beam(7, 16).Build(BuildingKind.Buffer, 2).Build(BuildingKind.Sorter)
            .Build(BuildingKind.Merger).Build(BuildingKind.DroneSender).Build(BuildingKind.DroneReceiver);

        internal override bool TakesMined(Vector3Int cell, MaterialId material)
        {
            if (!Kit.InRobotZone(Plots, cell)) return false;
            Audit.Feed(material, StationKit.Unit);
            return true;
        }

        internal override void OnBuild()
        {
            int store = Kit.Place(BuildingKind.Buffer, Place, 9, -6), sorter = Kit.Place(BuildingKind.Sorter, Place, 0, -7);
            int sender = Kit.Place(BuildingKind.DroneSender, Place, -11, -7), receiver = Kit.Place(BuildingKind.DroneReceiver, Plots[1], 0, 0);
            int merger = Kit.Place(BuildingKind.Merger, Place, 8, -14), tailings = Kit.Place(BuildingKind.Buffer, Place, -7, -15);
            if (store <= 0 || sorter <= 0 || sender <= 0 || receiver <= 0 || merger <= 0 || tailings <= 0) return;
            var rules = SorterRules.With(null, 0, SorterMode.Filter, SorterRules.Bit(MaterialId.IronOre), 1);
            rules = SorterRules.With(rules, 1, SorterMode.Filter, SorterRules.Bit(MaterialId.CopperOre), 1);
            rules = SorterRules.With(rules, 2, SorterMode.Rest, 0, 1);
            if (!Kit.Buildings.SetConfig(sorter, rules)) Notes.Add("Sortierer: Regeln abgelehnt");
            var route = CourierRules.With(Kit.Buildings.Find(sender).Config, CourierRules.TargetField, receiver);
            route = CourierRules.With(route, CourierRules.StartField, (int)CourierStart.MinLoad);
            route = CourierRules.With(route, CourierRules.ThresholdField, 5);
            if (!Miner.ConfigureCourier(sender, route, Miner.RiderId)) Notes.Add("Sender: Route abgelehnt");

            Kit.ChainFrom("Lager → Sortierer", store, 0, 0, sorter, BeamTiers.MkIII, 3);
            Kit.ChainFrom("Sortierer A → Eisen-Port", sorter, 0, Kit.PortOf(MaterialId.IronOre), 0, BeamTiers.MkIII, 3);
            Kit.ChainFrom("Sortierer B → Sender", sorter, 1, 0, sender, BeamTiers.MkIII, 3);
            Kit.ChainFrom("Sortierer C → Zusammenführer", sorter, 2, 0, merger, BeamTiers.MkIII, 3);
            Kit.ChainFrom("Zusammenführer → Abraum", merger, 0, 0, tailings, BeamTiers.MkIII, 3);
            Kit.ChainFrom("Empfänger → Kupfer-Port", receiver, 0, Kit.PortOf(MaterialId.CopperOre), 0, BeamTiers.MkIII, 3);
            int robot = Kit.Robot(Miner.Precision, Place, TestWorldLayout.MixedField.x, TestWorldLayout.MixedField.y, 16, 16);
            if (robot >= 0) Kit.ChainFromBox("Roboterkiste → Lager", Miner.Precision, robot, store);
            World.SwitchRobots(this, true);
        }

        private Building Tailings
        {
            get
            {
                var merger = LineFrom(Find(BuildingKind.Merger));
                return merger == null ? null : Kit.Buildings.Find(merger.EndpointId);
            }
        }

        /// <summary>The tailings store is full: stone backs up through merger and sorter to the robot.</summary>
        private void Surplus()
        {
            var tailings = Tailings;
            if (tailings != null) Feed(tailings.Content, MaterialId.Soil, Metres(tailings.Content.Free));
        }

        private void Switch(bool off)
        {
            var sorter = Find(BuildingKind.Sorter);
            if (sorter != null && sorter.SwitchedOff != off) Miner.Buildings.SwitchFor(sorter.Id, off, Miner.RiderId);
        }

        private void Repair()
        {
            Switch(false);
            var tailings = Tailings;
            if (tailings != null)
            {
                var bin = NewBin();
                BufferRules.Take(tailings.Content, bin);
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++) Audit.Feed((MaterialId)m, -bin.AmountOf((MaterialId)m));
                World.Ledger.Discard(bin);
            }
            World.SwitchRobots(this, true);
        }

        internal override void Collect(StationReport report)
        {
            var sorter = Find(BuildingKind.Sorter);
            var receiver = Find(BuildingKind.DroneReceiver);
            BeamLine iron = LineFrom(sorter), copper = LineFrom(receiver);
            var tailings = Tailings;
            report.Check("testworld.row.connected", iron != null && copper != null && tailings != null && sorter != null &&
                LineFrom(sorter, 1) != null && LineFrom(sorter, 2) != null && Kit.Beams.LineAtEndpoint(sorter.Id) != null);
            if (iron == null || copper == null || tailings == null || sorter == null) return;
            report.Check("testworld.row.ironFlows", iron.Chain.Delivered > 0, true);
            report.Check("testworld.row.copperFlows", copper.Chain.Delivered > 0, true);
            report.Info("testworld.row.arrived", Metres(iron.Chain.Delivered), StationUnit.CubicMetres, MaterialId.IronOre);
            report.Info("testworld.row.arrived", Metres(copper.Chain.Delivered), StationUnit.CubicMetres, MaterialId.CopperOre);
            report.Info("testworld.row.tailings", Metres(tailings.Content.Amount), StationUnit.CubicMetres);
            report.Compare("testworld.row.foreign", 0, Metres(tailings.Content.AmountOf(MaterialId.IronOre) + tailings.Content.AmountOf(MaterialId.CopperOre)));
            report.Info("testworld.row.blocked", iron.Chain.Blocked || LineFrom(sorter, 2)?.Chain.Blocked == true ? 1 : 0, StationUnit.YesNo);
            Balance(report);
        }
    }
}
