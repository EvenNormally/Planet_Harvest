using System.Collections;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>Shared parts of the chain stations: the chain into a building from outside, and the usual rows.</summary>
    internal abstract class ChainStation : DigStation
    {
        protected ChainStation(string id, string place = null) : base(id, place) { }

        /// <summary>The account starts from what the station holds now (after a scenario took material away on purpose).</summary>
        protected void Rebase()
        {
            Audit.BeginCount();
            Kit.Count(Plots, Audit);
            Audit.Rebase();
        }

        /// <summary>A hand-filled chain into the station's building; its funnel stands at (x, z) of the main plot.</summary>
        protected BeamLine Into(string name, Building building, float x, float z, int tier = BeamTiers.MkIII, params Vector3[] via) =>
            building == null ? null : Kit.Chain(name, At(x, z), 0, building.Id, null, tier, false, via);

        /// <summary>The chain that ends in a building, port or – both zero – anywhere, starting nearest to (x, z).</summary>
        protected BeamLine Line(float x, float z, float range = 5) => Kit.LineAt(At(x, z), range);

        protected Building Find(BuildingKind kind, int index = 0) => Kit.Find(Plots, kind, index);

        protected BeamLine LineFrom(Building building, int outlet = 0)
        {
            if (building == null) return null;
            var link = new BeamLinkRef(BeamDevice.Building, building.Id, outlet);
            foreach (var line in Kit.Beams.Lines) if (line.Feeds(link)) return line;
            return null;
        }

        /// <summary>Everything the chain was given has to arrive; what is still under way counts as running.</summary>
        protected void Arrived(StationReport report, BeamLine line, MaterialId material)
        {
            report.Check("testworld.row.connected", line != null && Kit.Beams.IsConnected(line));
            if (line != null) report.Reach("testworld.row.arrived", Metres(Audit.Fed(material)), Metres(line.Chain.Delivered), material: material);
        }
    }

    /// <summary>41: funnel, one mast, stone port.</summary>
    internal sealed class DirectChainStation : ChainStation
    {
        public DirectChainStation() : base("41") => Scenario("refill", Refill);
        public override StationBudget Budget => new StationBudget().Beam(1, 1);

        internal override void OnBuild()
        {
            Kit.Chain("Direktkette", At(0, 0), Kit.PortOf("41"), 0);
            Refill();
        }

        private void Refill() => Feed(Line(0, 0), MaterialId.Stone, 90);

        internal override void Collect(StationReport report)
        {
            Arrived(report, Line(0, 0), MaterialId.Stone);
            Balance(report);
        }
    }

    /// <summary>42: a long chain in a curve over the hill to the soil port.</summary>
    internal sealed class LongChainStation : ChainStation
    {
        public LongChainStation() : base("42") => Scenario("refill", Refill);
        public override StationBudget Budget => new StationBudget().Beam(1, 5);

        internal override void OnBuild()
        {
            // Over the hill's flank, then a bend back towards the port.
            Kit.Chain("Lange Kette", At(6, 15), Kit.PortOf("42"), 0, null, BeamTiers.MkIII, false, At(2, 2), At(-9, -10));
            Refill();
        }

        private void Refill() => Feed(Line(6, 15), MaterialId.Soil, 90);

        internal override void Collect(StationReport report)
        {
            var line = Line(6, 15);
            Arrived(report, line, MaterialId.Soil);
            if (line != null)
            {
                float low = float.MaxValue, high = 0;
                for (int i = 0; i < line.NodeCount; i++)
                {
                    float r = line.NodeLocal(i).magnitude;
                    low = Mathf.Min(low, r);
                    high = Mathf.Max(high, r);
                }
                report.Info("testworld.row.masts", line.MastCount);
                report.Info("testworld.row.climb", high - low, StationUnit.Metres);
            }
            Balance(report);
        }
    }

    /// <summary>43: throughput per beam tier; the slowest node limits the whole chain.</summary>
    internal sealed class TierStation : ChainStation
    {
        private const float HopperX = -2, HopperZ = 9;
        /// <summary>The rate is a mean over some seconds: right after a change it still rises or falls.</summary>
        private const float SettleSeconds = 14;
        private float settled;

        public TierStation() : base("43")
        {
            for (int tier = 0; tier <= BeamTiers.Highest; tier++)
            {
                int wanted = tier;
                Scenario("mk" + (tier + 1), () => Build(wanted, false));
            }
            Scenario("slowNode", () => Build(BeamTiers.MkIII, true));
        }

        public override StationBudget Budget => new StationBudget().Beam(1, 2).Build(BuildingKind.Buffer);

        internal override void OnBuild()
        {
            int id = Kit.Place(BuildingKind.Buffer, Place, 4, -8);
            if (id <= 0) return;
            if (!Kit.Upgrade(id, 2)) Notes.Add("Puffer: " + Kit.LastReason);
            Build(BeamTiers.MkII, false);
        }

        private void Build(int tier, bool slowNode)
        {
            var buffer = Find(BuildingKind.Buffer);
            if (buffer == null) return;
            var old = Kit.Beams.LineAtEndpoint(buffer.Id);
            var bin = new HarvestInventory(long.MaxValue / 4);
            if (old != null && !Kit.RemoveLine(old, bin)) return;
            World.Ledger.Discard(bin);
            // An empty buffer keeps the target from limiting the measurement.
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                World.Ledger.Discard((MaterialId)m, buffer.Content.TransferTo(bin, (MaterialId)m, long.MaxValue / 8));
            Audit.Clear();
            Vector3 a = At(-6, 5), b = At(-6, -2);
            var line = Kit.Chain("Stufenkette", At(HopperX, HopperZ), 0, buffer.Id, null, slowNode ? BeamTiers.MkI : tier, false, a, b);
            if (line != null && slowNode)
                for (int node = 0; node < line.NodeCount; node++)
                    if (node != 1 && !Kit.Beams.TryUpgradeNode(line, node, Kit.Freight, out string reason, tier)) Notes.Add("Aufwertung: " + reason);
            settled = SettleSeconds;
        }

        internal override void OnTick(float seconds)
        {
            settled = Mathf.Max(0, settled - seconds);
            var line = Current();
            // The hopper never runs dry while the buffer has room: the beam alone sets the pace.
            if (line != null && line.Chain.Hopper.Free >= line.Chain.Hopper.Capacity / 4) Feed(line, MaterialId.Stone, Metres(line.Chain.Hopper.Free));
        }

        private BeamLine Current()
        {
            var buffer = Find(BuildingKind.Buffer);
            return buffer == null ? null : Kit.Beams.LineAtEndpoint(buffer.Id);
        }

        internal override void Collect(StationReport report)
        {
            var line = Current();
            report.Check("testworld.row.connected", line != null && Kit.Beams.IsConnected(line));
            if (line == null) return;
            int slowest = StationKit.SlowestTier(line);
            var status = Kit.Beams.Status(line);
            float expected = BeamTiers.CubicMetresPerMinute(slowest, line.Chain.StepSeconds);
            if (settled > 0 || status.Bottleneck == BeamBottleneck.Target) report.Info("testworld.row.rate", status.CubicMetresPerMinute, StationUnit.PerMinute);
            else report.Compare("testworld.row.rate", expected, status.CubicMetresPerMinute, StationUnit.PerMinute, expected * .06f);
            report.Info("testworld.row.slowestTier", slowest + 1);
            Balance(report);
        }
    }

    /// <summary>44: a mixed chain, three outlets by filter, three separate sinks.</summary>
    internal sealed class SorterStation : ChainStation
    {
        private static readonly MaterialId[] Mixed = { MaterialId.IronOre, MaterialId.CopperOre, MaterialId.Stone, MaterialId.Soil };

        /// <summary>The iron sink is closed: its iron goes over the overflow outlet C.</summary>
        private bool blocked;

        public SorterStation() : base("44")
        {
            Scenario("refill", Refill);
            Scenario("overflow", () => Again(true));
            Scenario("filter", () => Again(false));
        }

        public override StationBudget Budget => new StationBudget().Beam(4, 7).Build(BuildingKind.Sorter).Build(BuildingKind.Merger, 3);

        internal override void OnBuild()
        {
            int sorter = Kit.Place(BuildingKind.Sorter, Place, 0, 2);
            var rules = SorterRules.With(null, 0, SorterMode.Filter, SorterRules.Bit(MaterialId.IronOre), 1);
            rules = SorterRules.With(rules, 1, SorterMode.Filter, SorterRules.Bit(MaterialId.CopperOre), 1);
            rules = SorterRules.With(rules, 2, SorterMode.Rest, 0, 1);
            if (sorter > 0 && !Kit.Buildings.SetConfig(sorter, rules)) Notes.Add("Sortierer: Regeln abgelehnt");
            float[] x = { -12, 12, 0 }, z = { 2, 2, -13 };
            for (int o = 0; o < 3; o++)
            {
                int sink = Kit.Place(BuildingKind.Merger, Place, x[o], z[o]);
                if (sorter > 0 && sink > 0) Kit.ChainFrom("Ausgang " + (char)('A' + o), sorter, o, 0, sink, BeamTiers.MkIII, 3);
            }
            Into("Mischkette", Find(BuildingKind.Sorter), 0, 14);
            Refill();
        }

        /// <summary>
        /// All sinks are emptied and the mixture comes once more: with the iron sink closed and C as overflow (it takes the
        /// rest as well as the iron nobody else takes), or as built.
        /// </summary>
        private void Again(bool overflow)
        {
            var sorter = Find(BuildingKind.Sorter);
            var iron = sorter == null ? null : LineFrom(sorter, 0);
            if (iron == null) return;
            blocked = overflow;
            var rules = SorterRules.With(sorter.Config, 2, overflow ? SorterMode.Overflow : SorterMode.Rest, 0, 1);
            var inlet = MergerRules.WithInlet(Kit.Buildings.Find(iron.EndpointId)?.Config, iron.Id, !overflow, 1, 0, null);
            if (!Kit.Buildings.SetConfig(sorter.Id, rules) || !Kit.Buildings.SetConfig(iron.EndpointId, inlet)) Notes.Add("Überlauf: Regeln abgelehnt");
            for (int o = 0; o < 3; o++)
            {
                var content = Kit.Buildings.Find(LineFrom(sorter, o)?.EndpointId ?? 0)?.Content;
                if (content == null) continue;
                World.Ledger.Discard(content);
                content.Empty();
            }
            Rebase();
            Refill();
        }

        /// <summary>Twelve cubic metres of each, together less than one sink holds.</summary>
        private void Refill()
        {
            var line = Line(0, 14);
            foreach (var material in Mixed) Feed(line, material, 5);
        }

        internal override void Collect(StationReport report)
        {
            var sorter = Find(BuildingKind.Sorter);
            report.Check("testworld.row.connected", sorter != null && Kit.Beams.LineAtEndpoint(sorter.Id) != null);
            for (int o = 0; o < 3 && sorter != null; o++)
            {
                var line = LineFrom(sorter, o);
                var sink = line == null ? null : Kit.Buildings.Find(line.EndpointId);
                report.Check("testworld.row.outlet" + o, sink != null);
                if (sink == null) continue;
                long foreign = 0;
                foreach (var material in Mixed)
                {
                    bool mine = blocked && material == MaterialId.IronOre ? o == 2 : SorterRules.Candidates(sorter.Config, material) == 1 << o;
                    if (mine) report.Reach("testworld.row.arrived", Metres(Audit.Fed(material)), Metres(Stored(sink, material)), material: material);
                    else foreign += Stored(sink, material);
                }
                report.Compare("testworld.row.foreign", 0, Metres(foreign));
            }
            Balance(report);
        }
    }

    /// <summary>45: an even split by shares, and a second splitter in series behind its first outlet.</summary>
    internal sealed class ShareStation : ChainStation
    {
        private const double Load = 80;
        /// <summary>The hand-out goes in steps, so a share may differ by some packets.</summary>
        private const double Tolerance = 6;
        private double waiting;

        /// <summary>Reason of the last refused loop; null = not tried yet, empty = wrongly accepted.</summary>
        private string circle;

        public ShareStation() : base("45")
        {
            Scenario("again", Again);
            Scenario("circle", Circle);
            Scenario("priority", () => Order(SorterMode.Priority));
            Scenario("share", () => Order(SorterMode.Share));
        }

        public override StationBudget Budget => new StationBudget().Beam(5, 10).Build(BuildingKind.Sorter, 2).Build(BuildingKind.Merger, 3);

        internal override void OnBuild()
        {
            int first = Kit.Place(BuildingKind.Sorter, Place, 2, 5), second = Kit.Place(BuildingKind.Sorter, Place, -9, 5);
            if (first <= 0 || second <= 0) return;
            var even = SorterRules.With(null, 0, SorterMode.Share, 0, 1);
            even = SorterRules.With(even, 1, SorterMode.Share, 0, 1);
            var uneven = SorterRules.With(null, 0, SorterMode.Share, 0, 1);
            uneven = SorterRules.With(uneven, 1, SorterMode.Share, 0, 3);
            if (!Kit.Buildings.SetConfig(first, even) || !Kit.Buildings.SetConfig(second, uneven)) Notes.Add("Verteiler: Regeln abgelehnt");
            int a = Kit.Place(BuildingKind.Merger, Place, -14, -5), b = Kit.Place(BuildingKind.Merger, Place, -5, -9), c = Kit.Place(BuildingKind.Merger, Place, 12, -5);
            Upgrade(a);
            Upgrade(b);
            Upgrade(c);
            Kit.ChainFrom("A → zweiter Verteiler", first, 0, 0, second, BeamTiers.MkII, 3);
            if (c > 0) Kit.ChainFrom("B → Senke", first, 1, 0, c, BeamTiers.MkII, 3);
            if (a > 0) Kit.ChainFrom("Reihe A → Senke", second, 0, 0, a, BeamTiers.MkII, 3);
            if (b > 0) Kit.ChainFrom("Reihe B → Senke", second, 1, 0, b, BeamTiers.MkII, 3);
            // A mast at the start, not a funnel: the scenario "circle" offers it a source, which a funnel refuses anyway.
            Kit.MastChain("Kette in den Verteiler", At(-2, 13), 0, first);
            waiting = Load;
            circle = null;
        }

        private void Upgrade(int id)
        {
            if (id > 0 && !Kit.Upgrade(id, 1)) Notes.Add("Zusammenführer: " + Kit.LastReason);
        }

        /// <summary>The second splitter fed back into the first one would be a loop: refused.</summary>
        private void Circle()
        {
            Pair(out var first, out var second);
            var line = first == null ? null : Kit.Beams.LineAtEndpoint(first.Id);
            if (line == null || second == null) return;
            circle = Kit.Beams.TryLinkFeeder(line, new BeamLinkRef(BeamDevice.Building, second.Id, 2), out string reason) ? string.Empty : reason;
        }

        /// <summary>
        /// The first splitter in order instead of half and half: the load comes slower than outlet A carries, so B gets next
        /// to nothing. All sinks are emptied and the load comes once more.
        /// </summary>
        private void Order(SorterMode mode)
        {
            Pair(out var first, out var second);
            if (first == null || second == null) return;
            var rules = SorterRules.With(first.Config, 0, mode, 0, 1);
            rules = SorterRules.With(rules, 1, mode, 0, mode == SorterMode.Priority ? 2 : 1);
            if (!Kit.Buildings.SetConfig(first.Id, rules)) { Notes.Add("Vorrang: Regeln abgelehnt"); return; }
            foreach (var (sorter, outlet) in new[] { (first, 1), (second, 0), (second, 1) })
            {
                var content = Kit.Buildings.Find(LineFrom(sorter, outlet)?.EndpointId ?? 0)?.Content;
                if (content == null) continue;
                World.Ledger.Discard(content);
                content.Empty();
            }
            Rebase();
            waiting = Load;
        }

        /// <summary>Another load on top: the shares hold for the sum.</summary>
        private void Again() => waiting += Load;

        /// <summary>In order, the load comes no faster than outlet A (Mk II) carries alone: B gets only what A cannot take.</summary>
        private const double OrderedPerSecond = 5;

        internal override void OnTick(float seconds)
        {
            if (waiting <= 0) return;
            Pair(out var first, out _);
            bool ordered = first != null && SorterRules.Mode(first.Config, 0) == SorterMode.Priority;
            waiting -= Metres(Feed(Line(-2, 13), MaterialId.Stone, ordered ? System.Math.Min(waiting, OrderedPerSecond * seconds) : waiting));
        }

        private void Pair(out Building first, out Building second)
        {
            first = second = null;
            for (int i = 0; i < 2; i++)
            {
                var sorter = Find(BuildingKind.Sorter, i);
                if (sorter == null) break;
                if (SorterRules.Weight(sorter.Config, 1) == 3) second = sorter;
                else first = sorter;
            }
        }

        internal override void Collect(StationReport report)
        {
            Pair(out var first, out var second);
            report.Check("testworld.row.connected", first != null && second != null && LineFrom(first, 1) != null);
            if (first == null || second == null) return;
            double fed = Metres(Audit.Fed(MaterialId.Stone)), half = Sink(first, 1), quarter = Sink(second, 0), rest = Sink(second, 1);
            bool done = waiting <= 0 && half + quarter + rest >= fed - .5;
            if (SorterRules.Mode(first.Config, 0) == SorterMode.Priority)
            {
                report.Reach("testworld.row.first", fed, quarter + rest, StationUnit.CubicMetres, 2 * Tolerance);
                report.Compare("testworld.row.second", 0, half, StationUnit.CubicMetres, 2 * Tolerance);
            }
            else
            {
                Share(report, "testworld.row.share50", fed * .5, half, done);
                Share(report, "testworld.row.share12", fed * .125, quarter, done);
                Share(report, "testworld.row.share37", fed * .375, rest, done);
            }
            if (circle != null) report.Check("testworld.row.circleRefused", circle == "link.circle");
            Balance(report);
        }

        private static void Share(StationReport report, string key, double expected, double actual, bool done)
        {
            if (done) report.Compare(key, expected, actual, StationUnit.CubicMetres, Tolerance);
            else report.Reach(key, expected + Tolerance, actual, StationUnit.CubicMetres);
        }

        private double Sink(Building sorter, int outlet)
        {
            var line = LineFrom(sorter, outlet);
            return line == null ? 0 : Metres(Stored(Kit.Buildings.Find(line.EndpointId), MaterialId.Stone));
        }
    }

    /// <summary>46: three chains of different tiers into one merger and on to the port in front of it.</summary>
    internal sealed class MergerStation : ChainStation
    {
        private static readonly Vector2[] Hoppers = { new Vector2(-8, 3), new Vector2(0, 9), new Vector2(8, 3) };
        private static readonly int[] Tiers = { BeamTiers.MkI, BeamTiers.MkII, BeamTiers.MkIV };
        private static readonly MaterialId Goods = TestWorldLayout.PortMaterial("46");

        public MergerStation() : base("46")
        {
            Scenario("refill", Refill);
            Scenario("close", () => Inlet(false));
            Scenario("open", () => Inlet(true));
        }

        public override StationBudget Budget => new StationBudget().Beam(4, 5).Build(BuildingKind.Merger);

        internal override void OnBuild()
        {
            int merger = Kit.Place(BuildingKind.Merger, Place, 0, -3);
            if (merger <= 0) return;
            for (int i = 0; i < 3; i++) Kit.Chain("Eingang " + (i + 1), At(Hoppers[i].x, Hoppers[i].y), 0, merger, null, Tiers[i]);
            Kit.ChainFrom("Ausgang", merger, 0, Kit.PortOf("46"), 0, BeamTiers.MkIII, 3);
            Refill();
        }

        /// <summary>The player closes or opens the inlet of the slowest chain; every hopper gets another load.</summary>
        private void Inlet(bool on)
        {
            var merger = Find(BuildingKind.Merger);
            var line = Line(Hoppers[0].x, Hoppers[0].y, 3);
            if (merger == null || line == null) return;
            if (!Kit.Buildings.SetConfig(merger.Id, MergerRules.WithInlet(merger.Config, line.Id, on, 1, 0, null))) Notes.Add("Zufluss: Regeln abgelehnt");
            if (!on) Refill();
        }

        private void Refill()
        {
            foreach (var at in Hoppers) Feed(Line(at.x, at.y, 3), Goods, 6);
        }

        internal override void Collect(StationReport report)
        {
            var merger = Find(BuildingKind.Merger);
            report.Compare("testworld.row.inputs", 3, merger == null ? 0 : Kit.Beams.LinesAtEndpoint(merger.Id), StationUnit.None);
            double left = 0;
            foreach (var at in Hoppers)
            {
                var line = Line(at.x, at.y, 3);
                if (line != null) left += Metres(line.Chain.Hopper.Amount + line.Chain.Volume);
            }
            report.Info("testworld.row.inInputs", left, StationUnit.CubicMetres);
            var closed = Line(Hoppers[0].x, Hoppers[0].y, 3);
            if (merger != null && closed != null && !MergerRules.InletOn(merger.Config, closed.Id))
                report.Check("testworld.row.inletHolds", closed.Chain.Hopper.Amount + closed.Chain.Volume > 0);
            Arrived(report, LineFrom(merger), Goods);
            Balance(report);
        }
    }

    /// <summary>47: a junction mast hands one chain to two, evenly or by priority; both end in the same merger.</summary>
    internal sealed class JunctionStation : ChainStation
    {
        /// <summary>Load, and how far an even split may be off: one step volume of the mast.</summary>
        private const double Load = 24, Step = 4;

        public JunctionStation() : base("47")
        {
            Scenario("even", () => Again(JunctionRule.Even));
            Scenario("priority", () => Again(JunctionRule.Priority));
        }

        public override StationBudget Budget => new StationBudget().Beam(3, 3).Build(BuildingKind.Merger);

        private JunctionMast Junction
        {
            get
            {
                foreach (var junction in Kit.Beams.Junctions) if (TestWorldLayout.Contains(Place, junction.Local)) return junction;
                return null;
            }
        }

        private double waiting;
        private long first, second;

        internal override void OnBuild()
        {
            int merger = Kit.Place(BuildingKind.Merger, Place, 0, -11);
            if (merger <= 0) return;
            var line = Kit.Chain("Zulauf und Abgang 1", At(0, 11), 0, merger, null, BeamTiers.MkII, false, At(0, 4), At(-6, -4));
            Kit.Branch("Abgang 2", line, 1, At(6, -4), merger, BeamTiers.MkII);
            Count(JunctionRule.Even);
        }

        /// <summary>The merger is emptied, the rule set and the load sent again.</summary>
        private void Again(JunctionRule rule)
        {
            var merger = Find(BuildingKind.Merger);
            if (merger == null || Junction == null) return;
            World.Ledger.Discard(merger.Content);
            merger.Content.Empty();
            Rebase();
            Count(rule);
        }

        private void Count(JunctionRule rule)
        {
            var junction = Junction;
            waiting = Load;
            if (junction == null || junction.LeavingLines.Count < 2) return;
            Kit.Beams.TrySetJunctionRule(junction, rule);
            first = junction.LeavingLines[0].Chain.Delivered;
            second = junction.LeavingLines[1].Chain.Delivered;
        }

        internal override void OnTick(float seconds)
        {
            if (waiting > 0) waiting -= Metres(Feed(Line(0, 11, 3), MaterialId.CopperOre, waiting));
        }

        internal override void Collect(StationReport report)
        {
            var junction = Junction;
            bool stands = junction != null && junction.ArrivingLines.Count == 1 && junction.LeavingLines.Count == 2;
            report.Check("testworld.row.connected", stands);
            if (!stands) return;
            var leaving = junction.LeavingLines;
            bool even = junction.Logic.Rule == JunctionRule.Even;
            report.Reach("testworld.row.way1", even ? Load / 2 : Load, Metres(leaving[0].Chain.Delivered - first), tolerance: even ? Step : 1e-3);
            if (even) report.Reach("testworld.row.way2", Load / 2, Metres(leaving[1].Chain.Delivered - second), tolerance: Step);
            else report.Compare("testworld.row.way2", 0, Metres(leaving[1].Chain.Delivered - second));
            Balance(report);
        }
    }

    /// <summary>48: a chain into a store nobody empties backs up to its hopper; opening the outlet lets it drain.</summary>
    internal sealed class BacklogStation : ChainStation
    {
        private const double Load = 90;
        private static readonly MaterialId Goods = TestWorldLayout.PortMaterial("48");
        private double waiting;

        public BacklogStation() : base("48")
        {
            Scenario("open", Open);
            Scenario("close", Close);
        }

        public override StationBudget Budget => new StationBudget().Beam(2, 4).Build(BuildingKind.Merger);

        internal override void OnBuild()
        {
            int merger = Kit.Place(BuildingKind.Merger, Place, 0, -3);
            if (merger <= 0) return;
            Kit.Chain("Staukette", At(0, 8), 0, merger);
            waiting = Load;
        }

        /// <summary>The store runs off to the port.</summary>
        private void Open()
        {
            var merger = Find(BuildingKind.Merger);
            if (merger != null && LineFrom(merger) == null) Kit.ChainFrom("Abfluss", merger.Id, 0, Kit.PortOf("48"), 0, BeamTiers.MkIII, 3);
        }

        private void Close()
        {
            var line = LineFrom(Find(BuildingKind.Merger));
            if (line == null) return;
            // What already reached the elevator leaves this station's account; the rest goes back into the hopper.
            var bin = new HarvestInventory(long.MaxValue / 4);
            if (!Kit.RemoveLine(line, bin)) return;
            World.Ledger.Discard(bin);
            Rebase();
            waiting = Load;
        }

        internal override void OnTick(float seconds)
        {
            if (waiting <= 0) return;
            waiting -= Metres(Feed(Line(0, 8), Goods, waiting));
        }

        internal override void Collect(StationReport report)
        {
            var merger = Find(BuildingKind.Merger);
            var line = merger == null ? null : Kit.Beams.LineAtEndpoint(merger.Id);
            report.Check("testworld.row.connected", line != null);
            if (line == null) return;
            var status = Kit.Beams.Status(line);
            var outlet = LineFrom(merger);
            if (outlet == null)
            {
                bool full = merger.Content.Free < StationKit.Unit;
                report.Reach("testworld.row.storeFull", Metres(merger.Content.Capacity), Metres(merger.Content.Amount));
                report.Check("testworld.row.blocked", line.Chain.Blocked && status.Bottleneck == BeamBottleneck.Target, !full || waiting > 0);
                report.Info("testworld.row.backlog", Metres(status.Backlog), StationUnit.CubicMetres);
            }
            else
            {
                report.Reach("testworld.row.arrived", Metres(Audit.Fed(Goods)), Metres(outlet.Chain.Delivered), material: Goods);
                report.Check("testworld.row.flowing", !line.Chain.Blocked, true);
            }
            Balance(report);
        }
    }

    /// <summary>49: interruptions. The chain crosses nothing it could disturb; every break is shown and heals by itself.</summary>
    internal sealed class InterruptStation : ChainStation
    {
        private Vector3 home;

        public InterruptStation() : base("49")
        {
            Scenario("apart", Apart);
            Scenario("back", Back);
            Scenario("targetGone", TargetGone);
        }

        public override StationBudget Budget => new StationBudget().Beam(1, 2).Build(BuildingKind.Merger);

        internal override void OnBuild()
        {
            int merger = Kit.Place(BuildingKind.Merger, Place, 3, -6);
            if (merger <= 0) return;
            Kit.Chain("Unterbrechungskette", At(3, 8), 0, merger, null, BeamTiers.MkI, false, At(-4, 5), At(-4, -2));
            var line = Line(3, 8);
            if (line != null && line.MastCount > 0) home = Kit.World(line.NodeLocal(1));
            Feed(line, MaterialId.IronOre, 6);
        }

        /// <summary>Takes the first mast out: the gap to the next one is wider than the beam reaches.</summary>
        private void Apart()
        {
            var line = Line(3, 8);
            if (line == null || line.MastCount < 2) return;
            var spill = new HarvestInventory(long.MaxValue / 4);
            if (!Kit.Beams.TryRemoveNode(line, 1, Kit.Freight, spill, out string reason)) { Notes.Add("Mast entfernen: " + reason); return; }
            // A player gets the packets of the segment into the backpack; here they go back into the hopper.
            spill.TransferTo(line.Chain.Hopper, MaterialId.IronOre, line.Chain.Hopper.Free);
            World.Ledger.Discard(spill);
            Rebase();
            Feed(line, MaterialId.IronOre, 6);
        }

        private void Back()
        {
            var line = Line(3, 8);
            if (line == null || home == default || !Kit.Ground(Kit.Local(home), out var ground, out var normal)) return;
            int tier = Kit.Beams.BuildTier;
            Kit.Beams.BuildTier = BeamTiers.MkI;
            if (!Kit.Beams.TryInsertNode(line, 1, ground, Kit.Freight, out string reason, 0, normal)) Notes.Add("Mast einsetzen: " + reason);
            Kit.Beams.BuildTier = tier;
        }

        private void TargetGone()
        {
            var merger = Find(BuildingKind.Merger);
            if (merger == null) return;
            var bin = new HarvestInventory(long.MaxValue / 4);
            if (!Miner.Buildings.RemoveFor(merger.Id, bin, Miner.RiderId)) { Notes.Add("Abriss: " + Miner.Buildings.LastReason); return; }
            World.Ledger.Discard(bin);
            Rebase();
        }

        internal override void Collect(StationReport report)
        {
            var line = Line(3, 8);
            var merger = Find(BuildingKind.Merger);
            report.Check("testworld.row.chainStands", line != null);
            if (line == null) return;
            var status = Kit.Beams.Status(line);
            if (merger == null) report.Check("testworld.row.noTarget", status.Bottleneck == BeamBottleneck.NoTarget);
            else
            {
                report.Info("testworld.row.interrupted", status.Bottleneck == BeamBottleneck.Interrupted ? 1 : 0, StationUnit.YesNo);
                if (status.Bottleneck == BeamBottleneck.Interrupted) report.Info("testworld.row.breakDistance", status.BreakDistance, StationUnit.Metres);
                else report.Reach("testworld.row.arrived", Metres(Audit.Fed(MaterialId.IronOre)), Metres(Stored(merger, MaterialId.IronOre)), material: MaterialId.IronOre);
            }
            Balance(report);
        }
    }

    /// <summary>4A: chain, drone sender, flight, receiver, chain, crystal port.</summary>
    internal sealed class CourierStation : ChainStation
    {
        public CourierStation() : base("4A")
        {
            Scenario("refill", Refill);
            Scenario("startFull", () => Rule(CourierStart.Full, 0));
            Scenario("startMin", () => Rule(CourierStart.MinLoad, 5));
        }

        public override StationBudget Budget =>
            new StationBudget().Beam(1, 2).Build(BuildingKind.DroneSender).Build(BuildingKind.DroneReceiver);

        internal override void OnBuild()
        {
            // The sender stands outside, the receiver near the port: the material flies towards the elevator.
            int sender = Kit.Place(BuildingKind.DroneSender, Plots[1], 0, 0), receiver = Kit.Place(BuildingKind.DroneReceiver, Place, 0, 0);
            if (sender <= 0 || receiver <= 0) return;
            if (!Kit.Upgrade(sender, 1)) Notes.Add("Sender: " + Kit.LastReason);
            Rule(CourierStart.MinLoad, 5);
            Kit.ChainFrom("Empfänger → Kristall-Port", receiver, 0, Kit.PortOf("4A"), 0, BeamTiers.MkIII, 3);
            Refill();
        }

        private void Rule(CourierStart start, int threshold)
        {
            Building sender = Find(BuildingKind.DroneSender), receiver = Find(BuildingKind.DroneReceiver);
            if (sender == null || receiver == null) return;
            var route = CourierRules.With(sender.Config, CourierRules.TargetField, receiver.Id);
            route = CourierRules.With(route, CourierRules.StartField, (int)start);
            if (threshold > 0) route = CourierRules.With(route, CourierRules.ThresholdField, threshold);
            if (!Miner.ConfigureCourier(sender.Id, route, Miner.RiderId)) Notes.Add("Sender: Route abgelehnt");
        }

        private void Refill() => Feed(Find(BuildingKind.DroneSender)?.Content, MaterialId.Crystal, 100);

        internal override void Collect(StationReport report)
        {
            Building sender = Find(BuildingKind.DroneSender), receiver = Find(BuildingKind.DroneReceiver);
            report.Check("testworld.row.route", sender != null && receiver != null && CourierRules.Target(sender.Config) == receiver.Id);
            if (sender == null || receiver == null) return;
            report.Info("testworld.row.dronesAway", CourierRules.Away(Kit.Buildings.Couriers, sender.Id));
            report.Info("testworld.row.inSender", Metres(Stored(sender, MaterialId.Crystal)), StationUnit.CubicMetres);
            var line = LineFrom(receiver);
            report.Check("testworld.row.connected", line != null);
            // With the rule "minimum load" less than five cubic metres stay behind.
            double fed = Metres(Audit.Fed(MaterialId.Crystal)), left = Metres(Stored(sender, MaterialId.Crystal));
            if (line != null) report.Reach("testworld.row.arrived", fed - (left < 5 ? left : 0), Metres(line.Chain.Delivered), material: MaterialId.Crystal);
            Balance(report);
        }
    }

    /// <summary>4B (and 63): shore pump and floating pump, water chain, ball tank, water port; level of the pond.</summary>
    internal sealed class WaterStation : ChainStation
    {
        public WaterStation() : base("4B")
        {
            Scenario("mixing", Mixing);
            Scenario("drain", () => Fill(.02));
            Scenario("fill", () => Fill(1));
        }

        private static readonly BuildingKind[] Pumps = { BuildingKind.ShorePump, BuildingKind.FloatPump };
        private string mixing;
        private int Body => Kit.Planet.Earth.WaterBodyAt(TestWorldLayout.Direction(Place));

        public override StationBudget Budget => new StationBudget().Beam(3, 8).Build(BuildingKind.BallTank)
            .Build(BuildingKind.ShorePump).Build(BuildingKind.FloatPump).Build(BuildingKind.PumpHub);

        internal override void OnBuild()
        {
            mixing = null;
            int tank = Kit.Place(BuildingKind.BallTank, Place, 0, -31);
            int shore = Kit.Place(BuildingKind.ShorePump, Place, 12, -28), hub = Kit.Place(BuildingKind.PumpHub, Place, -14, -29);
            int floating = PlaceFloating();
            if (hub <= 0 || tank <= 0) return;
            if (shore > 0) Kit.ChainFrom("Uferpumpe → Kugeltank", shore, 0, 0, tank, BeamTiers.MkIII, 3, true);
            if (floating > 0)
            {
                var source = Kit.Source(floating);
                Kit.Chain("Schwimmpumpe → Kugeltank", At(-6, -28), 0, tank, source, BeamTiers.MkIII, true);
            }
            Kit.ChainFrom("Kugeltank → Wasser-Port", tank, 0, Kit.PortOf("4B"), 0, BeamTiers.MkIII, 4, true);
        }

        /// <summary>The floating pump is aimed at the water line, not at the bed.</summary>
        private int PlaceFloating()
        {
            Vector3 n = TestWorldLayout.Point(Place, 0, -12);
            Vector3 aim = n * Miner.Landscape.Water.Level(Body);
            var query = new BuildQuery { Kind = BuildingKind.FloatPump, Aim = aim, Direction = Kit.ToElevator(aim).normalized };
            int id = Miner.Buildings.PlaceFor(query, Kit.World(aim + n * 1.6f), 0, Miner.RiderId, out var check);
            if (id <= 0) Notes.Add("Schwimmpumpe: " + check.Reason);
            return id;
        }

        /// <summary>A water source offered to a chain for solids: refused (a funnel would refuse every source).</summary>
        private void Mixing()
        {
            var tank = Find(BuildingKind.BallTank);
            BeamLine solid = null;
            foreach (var line in Kit.Beams.Lines) if (!line.Water && line.MastStart && line.HasTarget) { solid = line; break; }
            if (tank == null || solid == null) return;
            Kit.Beams.TryLinkFeeder(solid, new BeamLinkRef(BeamDevice.Building, tank.Id, 0), out mixing);
        }

        private void Fill(double share)
        {
            var works = Miner.Water;
            long before = works.Drawn(Body);
            works.DeveloperSetFill(Body, share);
            // The pond's drawn volume is the mined side of the balance.
            World.Ledger.Discard(MaterialId.Water, works.Drawn(Body) - before);
        }

        internal override void Collect(StationReport report)
        {
            var tank = Find(BuildingKind.BallTank);
            report.Compare("testworld.row.inputs", 2, tank == null ? 0 : Kit.Beams.LinesAtEndpoint(tank.Id), StationUnit.None);
            foreach (var kind in Pumps)
            {
                var pump = Find(kind);
                var status = pump == null ? PumpStatus.NoWater : Miner.Buildings.PumpStatusOf(pump.Id);
                // The pond is small: once it is drained the pumps have to say so.
                bool dry = Miner.Water.Fill(Body) < .03;
                report.Check(kind == BuildingKind.ShorePump ? "testworld.row.shorePump" : "testworld.row.floatPump",
                    status == PumpStatus.Pumping || status == PumpStatus.Full || dry && (status == PumpStatus.Empty || status == PumpStatus.OutOfReach),
                    status == PumpStatus.OutOfReach);
            }
            var line = LineFrom(tank);
            report.Check("testworld.row.connected", line != null && Kit.Beams.IsConnected(line));
            if (line != null)
            {
                report.Info("testworld.row.arrived", Metres(line.Chain.Delivered), StationUnit.CubicMetres, MaterialId.Water);
                long solid = 0;
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                    if ((MaterialId)m != MaterialId.Water) solid += tank.Content.AmountOf((MaterialId)m) + line.Chain.Lane.AmountOf((MaterialId)m);
                report.Compare("testworld.row.foreign", 0, Metres(solid));
            }
            if (Miner.Water != null) report.Info("testworld.row.pond", Miner.Water.Fill(Body) * 100);
            if (mixing != null) report.Check("testworld.row.mixingRefused", mixing == "link.medium");
        }
    }
}
