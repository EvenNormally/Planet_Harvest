using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>4D: a store with a maximum stock hands everything above it to a second one through its overflow outlet.</summary>
    internal sealed class OverflowStation : ChainStation
    {
        private const int Maximum = 400;
        private const double Load = 700;
        private double waiting;

        public OverflowStation() : base("4D") => Scenario("again", Again);
        public override StationBudget Budget => new StationBudget().Beam(2, 3).Build(BuildingKind.Buffer).Build(BuildingKind.Silo);

        internal override void OnBuild()
        {
            int store = Kit.Place(BuildingKind.Buffer, Place, 0, 2), second = Kit.Place(BuildingKind.Silo, Place, 0, -10);
            if (store <= 0 || second <= 0) return;
            if (!Kit.Upgrade(store, 1)) Notes.Add("Lager: " + Kit.LastReason);
            var rules = StorageRules.WithMax(null, MaterialId.Stone, Maximum);
            rules = StorageRules.WithOutlet(rules, 0, OutletMode.Overflow, 1, 0, 0);
            if (!Kit.Buildings.SetConfig(store, rules)) Notes.Add("Lager: Regeln abgelehnt");
            if (!Kit.Buildings.SetConfig(second, StorageRules.WithOnly(null, MaterialId.Stone))) Notes.Add("Silo: Material abgelehnt");
            Kit.ChainFrom("Überlauf", store, 0, 0, second, BeamTiers.MkIII, 3);
            Into("Zulauf", Kit.Buildings.Find(store), 0, 13);
            waiting = Load;
        }

        /// <summary>Both stores are emptied and the same load comes once more.</summary>
        private void Again()
        {
            foreach (var kind in new[] { BuildingKind.Buffer, BuildingKind.Silo })
            {
                var building = Find(kind);
                if (building == null) continue;
                World.Ledger.Discard(building.Content);
                building.Content.Empty();
            }
            Rebase();
            waiting = Load;
        }

        internal override void OnTick(float seconds)
        {
            if (waiting > 0) waiting -= Metres(Feed(Line(0, 13), MaterialId.Stone, waiting));
        }

        internal override void Collect(StationReport report)
        {
            Building store = Find(BuildingKind.Buffer), second = Find(BuildingKind.Silo);
            report.Check("testworld.row.connected", store != null && second != null && LineFrom(store) != null);
            if (store == null || second == null) return;
            double kept = Metres(Stored(store, MaterialId.Stone));
            report.Reach("testworld.row.inStore", Maximum, kept);
            report.Reach("testworld.row.overflowed", Load - Maximum, Metres(Stored(second, MaterialId.Stone)));
            report.Check("testworld.row.belowMargin", kept <= Maximum + Metres(StorageRules.Margin(store.Content.Capacity)));
            Balance(report);
        }
    }

    /// <summary>66: a silo keeps its minimum stock; its outlet hands out the rest at no more than its limit per minute.</summary>
    internal sealed class ReserveStation : ChainStation
    {
        private const int Minimum = 1000, Limit = 480;
        private const double Load = 1400;
        private const float SettleSeconds = 14;
        private float settled;

        public ReserveStation() : base("66") => Scenario("again", Again);
        public override StationBudget Budget => new StationBudget().Beam(1, 2).Build(BuildingKind.Silo, 2);

        internal override void OnBuild()
        {
            int source = Kit.Place(BuildingKind.Silo, Place, 0, 6), target = Kit.Place(BuildingKind.Silo, Place, 0, -8);
            if (source <= 0 || target <= 0) return;
            var iron = StorageRules.WithOnly(null, MaterialId.IronOre);
            var rules = StorageRules.WithOutlet(StorageRules.WithMin(iron, MaterialId.IronOre, Minimum), 0, OutletMode.Normal, 1, Limit, 0);
            if (!Kit.Buildings.SetConfig(source, rules) || !Kit.Buildings.SetConfig(target, iron)) Notes.Add("Silo: Regeln abgelehnt");
            Kit.ChainFrom("Entnahme", source, 0, 0, target, BeamTiers.MkIII, 3);
            Fill();
        }

        private void Fill()
        {
            Feed(Find(BuildingKind.Silo)?.Content, MaterialId.IronOre, Load);
            settled = SettleSeconds;
        }

        private void Again()
        {
            for (int i = 0; i < 2; i++)
            {
                var silo = Find(BuildingKind.Silo, i);
                if (silo == null) continue;
                World.Ledger.Discard(silo.Content);
                silo.Content.Empty();
            }
            Rebase();
            Fill();
        }

        internal override void OnTick(float seconds) => settled = settled > seconds ? settled - seconds : 0;

        internal override void Collect(StationReport report)
        {
            Building source = Find(BuildingKind.Silo), target = Find(BuildingKind.Silo, 1);
            var line = source == null ? null : LineFrom(source);
            report.Check("testworld.row.connected", line != null && Kit.Beams.IsConnected(line));
            if (line == null || target == null) return;
            report.Check("testworld.row.reserve", Stored(source, MaterialId.IronOre) >= Minimum * StationKit.Unit);
            report.Reach("testworld.row.arrived", Load - Minimum, Metres(Stored(target, MaterialId.IronOre)), material: MaterialId.IronOre);
            float rate = Kit.Beams.Status(line).CubicMetresPerMinute;
            if (settled > 0 || StorageRules.Offers(source, 0, MaterialId.IronOre) == 0) report.Info("testworld.row.rate", rate, StationUnit.PerMinute);
            else report.Compare("testworld.row.rate", Limit, rate, StationUnit.PerMinute, Limit * .06f);
            Balance(report);
        }
    }

    /// <summary>67: silo and industrial store through all levels; a silo refuses every material but its own.</summary>
    internal sealed class BigStoreStation : ChainStation
    {
        private static readonly double[][] Expected = { new double[] { 1600, 6400, 25600 }, new double[] { 40000, 160000 } };
        private static readonly BuildingKind[] Kinds = { BuildingKind.Silo, BuildingKind.GreatStore };
        private readonly double[][] capacity = { new double[3], new double[2] };
        private bool measured, partial, returned, refused;

        public BigStoreStation() : base("67") => Scenario("tour", Tour);
        public override StationBudget Budget => new StationBudget().Build(BuildingKind.Silo).Build(BuildingKind.GreatStore);

        internal override void OnBuild()
        {
            measured = false;
            Kit.Place(BuildingKind.Silo, Place, -8, 0);
            Kit.Place(BuildingKind.GreatStore, Place, 6, 0);
            Choose();
        }

        private void Choose()
        {
            var silo = Find(BuildingKind.Silo);
            if (silo != null && !Kit.Buildings.SetConfig(silo.Id, StorageRules.WithOnly(null, MaterialId.Stone))) Notes.Add("Silo: Material abgelehnt");
        }

        private void Tour()
        {
            partial = returned = refused = true;
            int me = Miner.RiderId;
            for (int k = 0; k < Kinds.Length; k++)
            {
                var store = Find(Kinds[k]);
                if (store == null) return;
                if (store.Level > 0)
                {
                    // The tour starts at the first level again.
                    var bin = NewBin();
                    if (!Miner.Buildings.RemoveFor(store.Id, bin, me)) { Notes.Add("Abriss: " + Miner.Buildings.LastReason); return; }
                    World.Ledger.Discard(bin);
                    Kit.Place(Kinds[k], Place, k == 0 ? -8 : 6, 0);
                    Choose();
                }
                for (int level = 0; level < Expected[k].Length; level++)
                {
                    int id = Find(Kinds[k]).Id;
                    if (level > 0 && !Kit.Upgrade(id, 1)) { Notes.Add("Aufwertung: " + Kit.LastReason); return; }
                    store = Kit.Buildings.Find(id);
                    capacity[k][level] = Metres(store.Content.Capacity);
                    long room = store.Content.Free, spare = 10 * StationKit.Unit;
                    var pack = NewBin();
                    if (Kinds[k] == BuildingKind.Silo)
                    {
                        pack.TryAdd(MaterialId.IronOre, spare);
                        refused &= !Miner.Buildings.StoreFor(id, pack, me) && pack.Amount == spare;
                        pack.Empty();
                    }
                    pack.TryAdd(MaterialId.Stone, room + spare);
                    partial &= Miner.Buildings.StoreFor(id, pack, me) && pack.Amount == spare && store.Content.Free == 0;
                    returned &= Miner.Buildings.TakeFor(id, pack, me) && pack.Amount == room + spare && store.Content.Amount == 0;
                }
            }
            measured = true;
        }

        internal override void Collect(StationReport report)
        {
            report.Check("testworld.row.storeStands", Find(BuildingKind.Silo) != null && Find(BuildingKind.GreatStore) != null);
            if (!measured) return;
            for (int k = 0; k < Kinds.Length; k++)
                for (int level = 0; level < Expected[k].Length; level++)
                    report.Compare("testworld.row." + (k == 0 ? "silo" : "greatstore") + (level + 1), Expected[k][level], capacity[k][level]);
            report.Check("testworld.row.partialAll", partial);
            report.Check("testworld.row.returnedAll", returned);
            report.Check("testworld.row.foreignRefused", refused);
        }
    }
}
