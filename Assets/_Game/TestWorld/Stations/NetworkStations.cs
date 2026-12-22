using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>4C: three hoppers with four materials share one trunk (two chains join it); a sorter parts them again.</summary>
    internal sealed class TrunkStation : ChainStation
    {
        private static readonly MaterialId[] Mixed = { MaterialId.IronOre, MaterialId.CopperOre, MaterialId.Stone, MaterialId.Soil };
        /// <summary>Hoppers of the trunk and of the two chains that join it.</summary>
        private static readonly Vector2[] Starts = { new Vector2(0, 20), new Vector2(-15, 17), new Vector2(15, 17) };
        private const double Load = 20;
        /// <summary>What still has to be handed to each hopper, per material of <see cref="Mixed"/>.</summary>
        private readonly double[,] waiting = new double[3, 4];

        public TrunkStation() : base("4C") => Scenario("refill", Refill);
        public override StationBudget Budget => new StationBudget().Beam(6, 10).Build(BuildingKind.Sorter).Build(BuildingKind.Buffer, 2);

        internal override void OnBuild()
        {
            int sorter = Kit.Place(BuildingKind.Sorter, Place, 0, -4);
            var rules = SorterRules.With(null, 0, SorterMode.Filter, SorterRules.Bit(MaterialId.IronOre) | SorterRules.Bit(MaterialId.CopperOre), 1);
            rules = SorterRules.With(rules, 1, SorterMode.Rest, 0, 1);
            if (sorter <= 0) return;
            if (!Kit.Buildings.SetConfig(sorter, rules)) Notes.Add("Sortierer: Regeln abgelehnt");
            for (int o = 0; o < 2; o++)
            {
                int store = Kit.Place(BuildingKind.Buffer, Place, o == 0 ? -14 : 14, -6);
                if (store > 0) Kit.ChainFrom("Ausgang " + (char)('A' + o), sorter, o, 0, store, BeamTiers.MkIII, 3);
            }
            var trunk = Kit.Chain("Hauptleitung", At(0, 20), 0, sorter, null, BeamTiers.MkIII, false, At(0, 12), At(0, 4));
            for (int side = 1; side <= 2; side++) Kit.Merge("Zulauf " + (side + 1), At(Starts[side].x, Starts[side].y), trunk, 1, BeamTiers.MkII);
            Refill();
        }

        private void Refill()
        {
            for (int h = 0; h < 3; h++) for (int m = 0; m < 4; m++) waiting[h, m] += Load / 4;
        }

        internal override void OnTick(float seconds)
        {
            for (int h = 0; h < 3; h++)
                for (int m = 0; m < 4; m++)
                    if (waiting[h, m] > 0) waiting[h, m] -= Metres(Feed(Line(Starts[h].x, Starts[h].y, 4), Mixed[m], waiting[h, m]));
        }

        internal override void Collect(StationReport report)
        {
            var sorter = Find(BuildingKind.Sorter);
            JunctionMast junction = null;
            foreach (var other in Kit.Beams.Junctions) if (TestWorldLayout.Contains(Place, other.Local)) junction = other;
            report.Check("testworld.row.connected", sorter != null && junction != null && junction.ArrivingLines.Count == 3 && junction.LeavingLines.Count == 1);
            for (int o = 0; o < 2 && sorter != null; o++)
            {
                var line = LineFrom(sorter, o);
                var store = line == null ? null : Kit.Buildings.Find(line.EndpointId);
                report.Check("testworld.row.outlet" + o, store != null);
                if (store == null) continue;
                long foreign = 0;
                foreach (var material in Mixed)
                {
                    if (SorterRules.Candidates(sorter.Config, material) == 1 << o)
                        report.Reach("testworld.row.arrived", Metres(Audit.Fed(material)), Metres(Stored(store, material)), material: material);
                    else foreign += Stored(store, material);
                }
                report.Compare("testworld.row.foreign", 0, Metres(foreign));
            }
            Balance(report);
        }
    }

    /// <summary>4E: nobody takes the iron of a mixed chain. It backs up to its source; the copper beside it keeps flowing.</summary>
    internal sealed class BlockadeStation : ChainStation
    {
        private const float SettleSeconds = 14;
        private float settled;

        public BlockadeStation() : base("4E") => Scenario("again", Again);
        public override StationBudget Budget => new StationBudget().Beam(2, 4).Build(BuildingKind.Sorter).Build(BuildingKind.Buffer);

        internal override void OnBuild()
        {
            int sorter = Kit.Place(BuildingKind.Sorter, Place, 0, 0), store = Kit.Place(BuildingKind.Buffer, Place, 0, -11);
            if (sorter <= 0 || store <= 0) return;
            if (!Kit.Upgrade(store, 2)) Notes.Add("Puffer: " + Kit.LastReason);
            var rules = SorterRules.With(null, 0, SorterMode.Filter, SorterRules.Bit(MaterialId.IronOre), 1);
            rules = SorterRules.With(rules, 1, SorterMode.Filter, SorterRules.Bit(MaterialId.CopperOre), 1);
            if (!Kit.Buildings.SetConfig(sorter, rules)) Notes.Add("Sortierer: Regeln abgelehnt");
            Kit.ChainFrom("Kupferausgang", sorter, 1, 0, store, BeamTiers.MkII, 3);
            Into("Mischkette", Find(BuildingKind.Sorter), 0, 13, BeamTiers.MkII);
            settled = SettleSeconds;
        }

        /// <summary>Store and sorter are emptied: the iron has to back up once more.</summary>
        private void Again()
        {
            foreach (var kind in new[] { BuildingKind.Sorter, BuildingKind.Buffer })
            {
                var building = Find(kind);
                if (building == null) continue;
                World.Ledger.Discard(building.Content);
                building.Content.Empty();
            }
            Rebase();
            settled = SettleSeconds;
        }

        internal override void OnTick(float seconds)
        {
            var line = Line(0, 13);
            var target = Kit.Beams.FindEndpoint(Find(BuildingKind.Sorter)?.Id ?? 0);
            if (line == null || target == null) return;
            // Both materials wait in the hopper all the time, each in its half, but only what the chain would take from any
            // source of the game: material without room at the target stays where it is.
            foreach (var material in new[] { MaterialId.IronOre, MaterialId.CopperOre })
            {
                long room = line.Chain.Hopper.Capacity / 2 - line.Chain.Hopper.AmountOf(material);
                long wanted = System.Math.Min(room, BeamIntake.Room(line.Chain, target, material));
                if (wanted > 0 && (room > line.Chain.Hopper.Capacity / 8 || wanted < room)) Feed(line, material, Metres(wanted));
            }
            if (Backed) settled = Mathf.Max(0, settled - seconds);
        }

        /// <summary>The sorter took all the iron it can hold.</summary>
        private bool Backed
        {
            get
            {
                var sorter = Find(BuildingKind.Sorter);
                return sorter != null && Metres(Stored(sorter, MaterialId.IronOre)) >= SorterRules.BufferCubicMetres - .001;
            }
        }

        internal override void Collect(StationReport report)
        {
            var sorter = Find(BuildingKind.Sorter);
            var line = Line(0, 13);
            var copper = LineFrom(sorter, 1);
            report.Check("testworld.row.connected", line != null && copper != null && Kit.Beams.IsConnected(line) && Kit.Beams.IsConnected(copper));
            if (line == null || copper == null) return;
            report.Check("testworld.row.ironBacked", Backed, true);
            var status = Kit.Beams.Status(copper);
            float expected = BeamTiers.CubicMetresPerMinute(BeamTiers.MkII, copper.Chain.StepSeconds);
            if (settled > 0 || status.Bottleneck == BeamBottleneck.Target)
                report.Info("testworld.row.rate", status.CubicMetresPerMinute, StationUnit.PerMinute, MaterialId.CopperOre);
            else
                report.Compare("testworld.row.rate", expected, status.CubicMetresPerMinute, StationUnit.PerMinute, expected * .1f, MaterialId.CopperOre);
            Balance(report);
        }
    }

    /// <summary>
    /// 4F: a route planned over two points is built in one go, all of it masts; it stands and costs what the preview said.
    /// </summary>
    internal sealed class RouteStation : ChainStation
    {
        private const double Load = 12;
        private int plannedNodes, plannedPrice;
        private long paid;
        private bool built, refused, asked;
        private float waiting;

        public RouteStation() : base("4F")
        {
            Scenario("again", Again);
            Scenario("impossible", Blocked);
        }

        public override StationBudget Budget => new StationBudget().Beam(1, 7).Build(BuildingKind.Sorter);

        internal override void OnBuild()
        {
            asked = false;
            waiting = 0;
            if (Kit.Place(BuildingKind.Sorter, Place, 4, -11) > 0) Lay();
        }

        private RouteOrder Order(params Vector2[] points)
        {
            var order = new RouteOrder { endpoint = Find(BuildingKind.Sorter)?.Id ?? 0, tier = BeamTiers.MkII, points = new Vector3[points.Length] };
            for (int i = 0; i < points.Length; i++) order.points[i] = Kit.Local(At(points[i].x, points[i].y));
            return order;
        }

        private void Lay()
        {
            var order = Order(new Vector2(6, 12), new Vector2(-8, 6));
            var plan = new RoutePlan();
            built = false;
            if (!Kit.Beams.PlanRoute(order, plan)) { Notes.Add("Strecke: " + UI.Localization.Format(plan.Reason, plan.Argument)); return; }
            plannedNodes = plan.Nodes.Count;
            plannedPrice = plan.Price;
            long credits = Kit.Freight.Credits;
            built = Kit.Beams.TryBuildRoute(order, Kit.Freight, out var line, out string reason);
            paid = credits - Kit.Freight.Credits;
            if (!built) { Notes.Add("Strecke: " + reason); return; }
            Feed(line, MaterialId.CopperOre, Load);
        }

        private void Again()
        {
            var bin = NewBin();
            var line = Current;
            if (line != null && !Kit.RemoveLine(line, bin)) return;
            var sorter = Find(BuildingKind.Sorter);
            if (sorter != null) { World.Ledger.Discard(sorter.Content); sorter.Content.Empty(); }
            World.Ledger.Discard(bin);
            Audit.Clear();
            built = false;
            waiting = .3f;
        }

        /// <summary>The old masts are gone from the scene only after the frame that removed them.</summary>
        internal override void OnTick(float seconds)
        {
            if (waiting > 0 && (waiting -= seconds) <= 0) Lay();
        }

        /// <summary>A route whose first point lies inside the sorter: refused, nothing is built or paid.</summary>
        private void Blocked()
        {
            var sorter = Find(BuildingKind.Sorter);
            if (sorter == null) return;
            var order = Order(new Vector2(6, 12));
            order.points[0] = Kit.CentreOf(sorter);
            int lines = Kit.Beams.Lines.Count;
            long credits = Kit.Freight.Credits;
            asked = true;
            refused = !Kit.Beams.TryBuildRoute(order, Kit.Freight, out _, out _) && lines == Kit.Beams.Lines.Count && credits == Kit.Freight.Credits;
        }

        private BeamLine Current
        {
            get
            {
                var sorter = Find(BuildingKind.Sorter);
                return sorter == null ? null : Kit.Beams.LineAtEndpoint(sorter.Id);
            }
        }

        internal override void Collect(StationReport report)
        {
            var line = Current;
            if (line == null) { report.Check("testworld.row.connected", false, waiting > 0); return; }
            // After loading a save the plan is not known any more.
            if (built)
            {
                report.Compare("testworld.row.routeNodes", plannedNodes, line.NodeCount, StationUnit.None);
                report.Compare("testworld.row.routePrice", plannedPrice, paid, StationUnit.None);
            }
            if (asked) report.Check("testworld.row.routeRefused", refused);
            Arrived(report, line, MaterialId.CopperOre);
            Balance(report);
        }
    }

    /// <summary>4G: a chain in full flow is upgraded, gets a bypass and loses it again; nothing may be lost.</summary>
    internal sealed class RebuildStation : ChainStation
    {
        private const float SettleSeconds = 14, HopperX = 0, HopperZ = 14;
        private float settled;

        public RebuildStation() : base("4G")
        {
            Scenario("upgrade", Upgrade);
            Scenario("branch", Branch);
            Scenario("cut", Cut);
        }

        public override StationBudget Budget => new StationBudget().Beam(1, 5).Build(BuildingKind.Buffer);

        internal override void OnBuild()
        {
            int store = Kit.Place(BuildingKind.Buffer, Place, 0, -11);
            if (store <= 0) return;
            if (!Kit.Upgrade(store, 2)) Notes.Add("Puffer: " + Kit.LastReason);
            Kit.Chain("Umbaukette", At(HopperX, HopperZ), 0, store, null, BeamTiers.MkI, false, At(0, 8), At(-5, 3), At(-5, -3));
            settled = SettleSeconds;
        }

        private BeamLine First => Line(HopperX, HopperZ, 4);

        private bool Mine(BeamLine line) => TestWorldLayout.Contains(Place, line.NodeLocal(0));

        /// <summary>Lowest tier of all chains of the station: what the way can carry.</summary>
        private int Slowest
        {
            get
            {
                int tier = BeamTiers.Highest;
                foreach (var line in Kit.Beams.Lines) if (Mine(line)) tier = Mathf.Min(tier, StationKit.SlowestTier(line));
                return tier;
            }
        }

        private JunctionMast Junction
        {
            get
            {
                foreach (var junction in Kit.Beams.Junctions) 
                    if (junction.LeavingLines.Count > 1 && TestWorldLayout.Contains(Place, junction.Local)) return junction;
                return null;
            }
        }

        private void Upgrade()
        {
            int tier = Slowest + 1;
            if (First == null || tier > BeamTiers.MkIII) return;
            // The junction masts of a former bypass stay: the way may consist of several chains.
            foreach (var line in Kit.Beams.Lines)
                if (Mine(line) && StationKit.SlowestTier(line) < tier && !Kit.Beams.TryUpgradeRoute(line, tier, Kit.Freight, out string reason))
                    Notes.Add("Aufrüsten: " + reason);
            settled = SettleSeconds;
        }

        /// <summary>A bypass beside the way: it leaves at mast 1 and joins the same route again two masts further on.</summary>
        private void Branch()
        {
            var line = First;
            if (line == null || Junction != null) return;
            if (line.MastCount < 4) { Notes.Add("Umgehung: Strecke zu kurz"); return; }
            Vector3 from = line.NodeLocal(1), to = line.NodeLocal(3);
            string reason = null;
            foreach (float aside in new[] { 4f, -4, 5.5f, -5.5f })
            {
                var order = new RouteOrder
                {
                    startLine = line.Id, startNode = 1, startNodes = line.NodeCount, endLine = line.Id, endNode = 3, endNodes = line.NodeCount,
                    points = new[] { RoutePlanner.Along(from, to, RoutePlanner.Arc(from, to) / 2, aside) }, tier = line.Tier(1)
                };
                if (!Kit.Beams.TryBuildRoute(order, Kit.Freight, out bypass, out reason)) continue;
                settled = SettleSeconds;
                return;
            }
            Notes.Add("Umgehung: " + reason);
        }

        private BeamLine bypass;

        /// <summary>Takes the bypass away while cargo is on it.</summary>
        private void Cut()
        {
            if (Junction == null || bypass == null || Kit.Beams.FindLine(bypass.Id) != bypass) return;
            var bin = NewBin();
            string reason = null;
            bool gone = bypass.Into == null || Kit.Beams.TryCut(bypass, bin, out reason);
            for (int node = bypass.MastCount; gone && node >= 0; node--) gone = Kit.Beams.TryRemoveNode(bypass, node, Kit.Freight, bin, out reason);
            if (!gone) Notes.Add("Umgehung entfernen: " + reason);
            World.Ledger.Discard(bin);
            Rebase();
            settled = SettleSeconds;
        }

        internal override void OnTick(float seconds)
        {
            settled = Mathf.Max(0, settled - seconds);
            var line = First;
            if (line != null && line.Chain.Hopper.Free >= line.Chain.Hopper.Capacity / 4) Feed(line, MaterialId.Stone, Metres(line.Chain.Hopper.Free));
        }

        internal override void Collect(StationReport report)
        {
            var line = First;
            var junction = Junction;
            report.Check("testworld.row.connected", line != null && Kit.Beams.IsConnected(line));
            if (line == null) return;
            var status = Kit.Beams.Status(line);
            float expected = BeamTiers.CubicMetresPerMinute(Slowest, line.Chain.StepSeconds);
            if (settled > 0 || status.Bottleneck == BeamBottleneck.Target) report.Info("testworld.row.rate", status.CubicMetresPerMinute, StationUnit.PerMinute);
            else report.Compare("testworld.row.rate", expected, status.CubicMetresPerMinute, StationUnit.PerMinute, expected * .06f);
            report.Info("testworld.row.slowestTier", Slowest + 1);
            report.Info("testworld.row.branches", junction == null ? 0 : junction.LeavingLines.Count);
            Balance(report);
        }
    }
}
