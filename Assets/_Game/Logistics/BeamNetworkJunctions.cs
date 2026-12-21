using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>A junction mast in the world: its rules (<see cref="BeamJunction"/>), its place and its model.</summary>
    public sealed class JunctionMast
    {
        public BeamJunction Logic { get; }
        public int Id => Logic.Id;
        /// <summary>Planet-local foot.</summary>
        public Vector3 Local { get; internal set; }
        internal float Yaw, Foundation, FallSpeed;
        internal int CheckedTerrain = -1;
        internal bool Dirty = true;
        internal Transform Root;
        internal readonly List<Transform> Rings = new List<Transform>(2);
        internal readonly List<PartMotion> Motions = new List<PartMotion>(1);
        /// <summary>Order of the leaving chains (ids) for priority and overflow.</summary>
        internal readonly List<int> Order = new List<int>(BeamJunction.MaxOutlets);
        internal readonly List<BeamLine> Leaving = new List<BeamLine>(BeamJunction.MaxOutlets), Arriving = new List<BeamLine>(BeamJunction.MaxLinks);

        internal JunctionMast(BeamJunction logic) => Logic = logic;

        /// <summary>Chains that leave the mast, in the order of its rule.</summary>
        public IReadOnlyList<BeamLine> LeavingLines => Leaving;
        public IReadOnlyList<BeamLine> ArrivingLines => Arriving;
    }

    /// <summary>
    /// Junction masts of the network (ENTSCHEIDUNGEN.md #287, #291, #292). A junction is one mast shared by several chains:
    /// it is the last node of those that arrive and the first node of those that leave. Branching at a mast splits its chain
    /// there without spilling a packet; an open chain can end at a mast of another one. Chain and node still name it, so
    /// aiming, moving, upgrading and removing go through the same calls as for every other node.
    /// </summary>
    public sealed partial class BeamNetwork
    {
        /// <summary>Completed contracts before a mast may become a junction.</summary>
        public const int JunctionContracts = 3;
        private readonly List<JunctionMast> junctions = new List<JunctionMast>();
        private readonly List<BeamLine> order = new List<BeamLine>();
        private readonly HashSet<BeamLine> ordered = new HashSet<BeamLine>();
        private int nextJunction = 1, orderedAt = -1, orderedLines = -1, junctionCursor;
        // Junction being judged by nodeRule (move), set only during one placement evaluation.
        private JunctionMast ruleJunction;

        public IReadOnlyList<JunctionMast> Junctions => junctions;

        public JunctionMast FindJunction(int id)
        {
            if (id > 0) for (int i = 0; i < junctions.Count; i++) if (junctions[i].Id == id) return junctions[i];
            return null;
        }

        /// <summary>The junction mast that is this node, or null.</summary>
        public JunctionMast JunctionOf(BeamLine line, int node)
        {
            var logic = line != null && node >= 0 && node < line.Nodes.Count ? line.JunctionAt(node) : null;
            return logic != null ? FindJunction(logic.Id) : null;
        }

        /// <summary>What turning a mast of a tier into a junction costs on top of the mast.</summary>
        public int JunctionPriceOf(int tier) => MastPriceOf(tier);

        /// <summary>Credits invested in a node, handed back when it is removed.</summary>
        public int RefundOf(BeamLine line, int node) => line.Branch && line.MastCount == 0 ? 0
            : node == 0 && !line.Branch ? HopperPriceOf(line.Tier(0)) : NodeFactor(line, node) * MastPriceOf(line.Tier(node));

        /// <summary>A junction mast counts as two masts of its tier.</summary>
        private static int NodeFactor(BeamLine line, int node) => line.JunctionAt(node) != null ? 2 : 1;

        // ------------------------------------------------------------------ branch and merge
        /// <summary>Why mast <paramref name="node"/> cannot become a junction (localization key), or null (also for one).</summary>
        private string JunctionProblem(BeamLine line, int node, out object argument)
        {
            argument = null;
            if (line == null || !lines.Contains(line) || node < 0 || node >= line.Nodes.Count) return "place.gridChanged";
            if (line.JunctionAt(node) != null) return null;
            if (elevator.Freight.CompletedContracts < JunctionContracts) { argument = JunctionContracts; return "beam.junctionLocked"; }
            if (node == 0) return "beam.junctionHopper";
            // Its hand-over reaches the target directly: there would be no chain left behind the junction.
            if (node == line.MastCount && line.HasTarget) return "beam.junctionLast";
            return null;
        }

        /// <summary>
        /// Why no new chain may leave mast <paramref name="node"/> (localization key), or null. <paramref name="price"/> is
        /// what it costs (0 for a standing junction or the open end of a chain, which simply goes on).
        /// </summary>
        public string BranchProblem(BeamLine line, int node, out int price, out object argument)
        {
            price = 0;
            string problem = JunctionProblem(line, node, out argument);
            if (problem != null) return problem;
            var junction = JunctionOf(line, node);
            if (junction == null)
            {
                if (node < line.MastCount) price = JunctionPriceOf(line.Tier(node));
                return null;
            }
            int leaving = 0;
            foreach (var other in junction.Leaving) if (other.MastCount > 0) leaving++;
            if (leaving >= BeamJunction.MaxOutlets) { argument = BeamJunction.MaxOutlets; return "beam.junctionOutlets"; }
            return leaving + junction.Arriving.Count >= BeamJunction.MaxLinks ? "beam.junctionFull" : null;
        }

        /// <summary>
        /// Starts a new chain at mast <paramref name="node"/>: the mast becomes a junction (the chain behind it goes on as
        /// before) and the next mast extends the branch. The reason is localized.
        /// </summary>
        public bool TryBranch(BeamLine line, int node, EarthFreight wallet, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            string problem = BranchProblem(line, node, out int price, out object argument);
            if (problem != null) { reason = UI.Localization.Format(problem, argument); return false; }
            var junction = JunctionOf(line, node);
            if (junction == null && node == line.MastCount)
            {
                // The open end of a chain needs no junction to go on.
                reason = null;
                return TrySelect(line);
            }
            if (!wallet.Spend(price)) { reason = UI.Localization.Format("place.credits", price); return false; }
            junction ??= Split(line, node);
            BeamLine branch = null;
            foreach (var other in junction.Leaving) if (other.MastCount == 0) branch = other;
            if (branch == null)
            {
                branch = NewBranch(junction);
                lines.Add(branch);
            }
            SetActive(branch);
            DropEmptyBranches();
            Rewired();
            reason = null;
            return true;
        }

        /// <summary>
        /// Why the open chain <paramref name="open"/> may not end at mast <paramref name="node"/> of another chain
        /// (localization key), or null. <paramref name="price"/> is the surcharge for a mast that is no junction yet.
        /// </summary>
        public string MergeProblem(BeamLine open, BeamLine into, int node, out int price, out object argument)
        {
            price = 0;
            argument = null;
            int index = open != null ? lines.IndexOf(open) : -1;
            if (index < 0 || open.HasTarget) return "place.gridChanged";
            string problem = JunctionProblem(into, node, out argument);
            if (problem != null) return problem;
            if (open.Water != into.Water) return "link.medium";
            var junction = JunctionOf(into, node);
            if (junction == null)
            {
                price = JunctionPriceOf(into.Tier(node));
                // The junction would deliver to wherever the chain runs; its own beginning may not lie there.
                if (open == into || BeamLinks.TargetMakesCircle(this, index, into.Port > 0 ? 0 : into.EndpointId)) return "link.circle";
                if (CarriesRefused(open, into)) return "build.portMaterial";
            }
            else
            {
                if (junction.Arriving.Count + junction.Leaving.Count >= BeamJunction.MaxLinks) return "beam.junctionFull";
                if (BeamLinks.TargetMakesCircle(this, index, junction.Logic.EndpointId)) return "link.circle";
                if (CarriesRefused(open, junction.Logic)) return "build.portMaterial";
            }
            int last = open.Nodes.Count - 1;
            float distance = Vector3.Distance(Foot(open, last), Foot(into, node));
            if (distance > RangeOf(open.Tier(last))) { argument = distance; return "place.tooFar"; }
            return distance < Settings.MinimumSpacing ? "place.tooClose" : null;
        }

        private bool CarriesRefused(BeamLine line, BeamLine into)
        {
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (line.Chain.Hopper.AmountOf((MaterialId)m) + line.Chain.Lane.AmountOf((MaterialId)m) > 0 && !Takes(into, (MaterialId)m)) return true;
            return false;
        }

        /// <summary>Lets the open chain end at a mast of another chain, which becomes a junction. The reason is localized.</summary>
        public bool TryMerge(BeamLine open, BeamLine into, int node, EarthFreight wallet, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            string problem = MergeProblem(open, into, node, out int price, out object argument);
            if (problem != null) { reason = UI.Localization.Format(problem, argument); return false; }
            if (!wallet.Spend(price)) { reason = UI.Localization.Format("place.credits", price); return false; }
            var junction = JunctionOf(into, node) ?? Split(into, node);
            open.Chain.AddSegment(junction.Logic.Tier);
            open.Nodes.Add(junction.Local);
            open.Yaws.Add(junction.Yaw);
            open.Foundations.Add(junction.Foundation);
            open.FallSpeeds.Add(0);
            open.EndpointId = junction.Logic.EndpointId;
            open.Endpoint = junction.Logic;
            open.Sink.Material = MaterialId.None;
            if (Active == open) active = -1;
            // A junction at the open end of a chain has no way on yet: that is what the player builds next.
            foreach (var line in lines) if (line.From == junction.Logic && line.MastCount == 0) SetActive(line);
            Rewired();
            reason = null;
            return true;
        }

        /// <summary>Turns a mast into a junction: the part of the chain behind it becomes a chain of its own.</summary>
        private JunctionMast Split(BeamLine line, int node)
        {
            var building = Active;
            var junction = new JunctionMast(new BeamJunction(nextJunction++, line.Tier(node), line.Water))
            {
                Local = line.Nodes[node], Yaw = line.Yaws[node], Foundation = line.Foundations[node], FallSpeed = line.FallSpeeds[node]
            };
            junctions.Add(junction);
            endpoints.Add(junction.Logic);
            var tail = NewBranch(junction);
            // Both halves still belong to the route the player named.
            tail.Name = line.Name;
            line.Chain.SplitInto(node, tail.Chain);
            for (int i = node + 1; i < line.Nodes.Count; i++)
            {
                tail.Nodes.Add(line.Nodes[i]);
                tail.Yaws.Add(line.Yaws[i]);
                tail.Foundations.Add(line.Foundations[i]);
                tail.FallSpeeds.Add(line.FallSpeeds[i]);
            }
            Cut(line, node + 1);
            HandTarget(line, tail);
            line.EndpointId = junction.Logic.EndpointId;
            line.Endpoint = junction.Logic;
            lines.Insert(lines.IndexOf(line) + 1, tail);
            junction.Order.Add(tail.Id);
            SetActive(building == line ? tail : building);
            RefreshJunctions();
            return junction;
        }

        private BeamLine NewBranch(JunctionMast junction)
        {
            var line = new BeamLine(Settings, elevator.Freight) { Water = junction.Logic.Water, Id = nextLine++, From = junction.Logic };
            line.Chain.TrySetTier(0, junction.Logic.Tier);
            line.Nodes.Add(junction.Local);
            line.Yaws.Add(junction.Yaw);
            line.Foundations.Add(junction.Foundation);
            line.FallSpeeds.Add(0);
            line.LayoutRevision++;
            return line;
        }

        /// <summary>Drops the scene data of the nodes from <paramref name="from"/> on (the chain logic was cut already).</summary>
        private static void Cut(BeamLine line, int from)
        {
            int count = line.Nodes.Count - from;
            line.Nodes.RemoveRange(from, count);
            line.Yaws.RemoveRange(from, count);
            line.Foundations.RemoveRange(from, count);
            line.FallSpeeds.RemoveRange(from, count);
        }

        /// <summary>Passes a chain's target on to another chain.</summary>
        private void HandTarget(BeamLine from, BeamLine to)
        {
            from.Into?.ForgetInlet(from.Id);
            to.Port = from.Port;
            to.EndpointId = from.EndpointId;
            to.Endpoint = from.Endpoint;
            to.Sink.Material = PortMaterial(to.Port);
            Release(from);
            from.Sink.Material = MaterialId.None;
        }

        private void SetActive(BeamLine line) => active = line != null ? lines.IndexOf(line) : -1;

        /// <summary>After chains were cut or joined: every link, picture and order is judged again.</summary>
        private void Rewired()
        {
            RefreshJunctions();
            foreach (var line in lines)
            {
                line.LinksDirty = true;
                line.LayoutRevision++;
                line.CheckedTerrain = -1;
            }
            LayoutRevision++;
        }

        // ------------------------------------------------------------------ rule of a junction
        public bool TrySetJunctionRule(JunctionMast junction, JunctionRule rule)
        {
            if (Replica || junction == null || !junctions.Contains(junction) || rule < JunctionRule.Even || rule > JunctionRule.Overflow) return false;
            junction.Logic.Rule = rule;
            return true;
        }

        /// <summary>Moves a leaving chain one place up in the order (priority; the last one is the overflow).</summary>
        public bool TryRaiseOutlet(JunctionMast junction, int index)
        {
            if (Replica || junction == null || !junctions.Contains(junction) || index < 1 || index >= junction.Order.Count) return false;
            (junction.Order[index - 1], junction.Order[index]) = (junction.Order[index], junction.Order[index - 1]);
            RefreshJunctions();
            return true;
        }

        /// <summary>Tells every junction which chains arrive and leave now. No allocation when nothing changed.</summary>
        private void RefreshJunctions()
        {
            foreach (var junction in junctions)
            {
                arrivingNow.Clear();
                leavingNow.Clear();
                foreach (int id in junction.Order)
                    if (FindLine(id) is BeamLine known && known.From == junction.Logic) leavingNow.Add(known);
                foreach (var line in lines)
                {
                    if (line.Endpoint == junction.Logic) arrivingNow.Add(line);
                    if (line.From == junction.Logic && !leavingNow.Contains(line)) leavingNow.Add(line);
                }
                if (Same(arrivingNow, junction.Arriving) && Same(leavingNow, junction.Leaving)) continue;
                junction.Arriving.Clear();
                junction.Arriving.AddRange(arrivingNow);
                junction.Leaving.Clear();
                junction.Leaving.AddRange(leavingNow);
                junction.Order.Clear();
                var outlets = new List<JunctionOutlet>(leavingNow.Count);
                foreach (var line in junction.Leaving)
                {
                    junction.Order.Add(line.Id);
                    var own = line;
                    outlets.Add(new JunctionOutlet { Line = own.Id, Hopper = own.Chain.Hopper, Takes = m => Takes(own, m), Room = m => RoomOf(own, m) });
                }
                junction.Logic.SetOutlets(outlets);
                var chains = new List<BeamChain>(arrivingNow.Count);
                foreach (var line in junction.Arriving) chains.Add(line.Chain);
                junction.Logic.SetArrivals(chains);
            }
        }

        private readonly List<BeamLine> arrivingNow = new List<BeamLine>(), leavingNow = new List<BeamLine>();

        private static bool Same(List<BeamLine> a, List<BeamLine> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>
        /// How much more of a material a chain may take in (long.MaxValue = no limit). A port that takes nothing right now
        /// only counts the free first node, so a trunk does not fill up with what the port cannot take.
        /// </summary>
        private static long RoomOf(BeamLine line, MaterialId material) => line.Port > 0
            ? line.Chain.Blocked ? line.Chain.Hopper.FreeFor(material) : long.MaxValue
            : BeamIntake.Room(line.Chain, line.Endpoint, material);

        /// <summary>Order in which chains are stepped: those that leave a junction before those that arrive there.</summary>
        private void OrderLines()
        {
            if (orderedAt == LayoutRevision && orderedLines == lines.Count) return;
            orderedAt = LayoutRevision;
            orderedLines = lines.Count;
            order.Clear();
            ordered.Clear();
            for (int l = 0; l < lines.Count; l++) Follow(lines[l]);
        }

        private void Follow(BeamLine line)
        {
            if (!ordered.Add(line)) return;
            if (line.Into != null)
                for (int l = 0; l < lines.Count; l++) if (lines[l].From == line.Into) Follow(lines[l]);
            order.Add(line);
        }

        // ------------------------------------------------------------------ removing
        /// <summary>
        /// Why a junction mast cannot be removed (localization key), or null: at most one chain may arrive and one leave, so
        /// that what remains is a plain chain again.
        /// </summary>
        public string JunctionRemoveProblem(JunctionMast junction)
        {
            if (junction == null) return "build.removeBlocked";
            int leaving = 0;
            foreach (var line in junction.Leaving) if (line.MastCount > 0) leaving++;
            return leaving > 1 || junction.Arriving.Count > 1 || (junction.Arriving.Count == 0 && leaving > 0) ? "beam.junctionBusy" : null;
        }

        /// <summary>
        /// Removes a junction mast with full refund; the two chains that met there become one again. Loop, input buffer and the
        /// segment that disappears go into <paramref name="spill"/>. Nothing changes when they do not fit.
        /// </summary>
        private bool TryRemoveJunction(JunctionMast junction, EarthFreight wallet, HarvestInventory spill, out string reason)
        {
            string problem = JunctionRemoveProblem(junction);
            if (problem != null) { reason = UI.Localization.Text(problem); return false; }
            Array.Clear(spillLoad, 0, spillLoad.Length);
            AddLoad(junction, spillLoad);
            if (!Fits(spillLoad, spill)) { reason = UI.Localization.Text("beam.spillFull"); return false; }
            int refund = 2 * MastPriceOf(junction.Logic.Tier);
            var building = Active;
            MoveAll(junction.Logic.Loop, spill);
            BeamLine arriving = junction.Arriving.Count > 0 ? junction.Arriving[0] : null, onward = null;
            foreach (var line in new List<BeamLine>(junction.Leaving))
            {
                MoveAll(line.Chain.Hopper, spill);
                if (line.MastCount > 0) onward = line;
                else Discard(line);
            }
            if (arriving != null)
            {
                int node = arriving.MastCount;
                Release(arriving);
                if (onward != null)
                {
                    arriving.Chain.Append(onward.Chain);
                    for (int i = 1; i < onward.Nodes.Count; i++)
                    {
                        arriving.Nodes.Add(onward.Nodes[i]);
                        arriving.Yaws.Add(onward.Yaws[i]);
                        arriving.Foundations.Add(onward.Foundations[i]);
                        arriving.FallSpeeds.Add(onward.FallSpeeds[i]);
                    }
                    HandTarget(onward, arriving);
                    if (arriving.Name.Length == 0) arriving.Name = onward.Name;
                    if (building == onward) building = arriving;
                    Discard(onward);
                }
                // Fits: the content was counted above.
                arriving.Chain.TryRemoveNode(node, spill);
                arriving.Nodes.RemoveAt(node);
                arriving.Yaws.RemoveAt(node);
                arriving.Foundations.RemoveAt(node);
                arriving.FallSpeeds.RemoveAt(node);
                if (onward == null && (building == null || !lines.Contains(building))) building = arriving;
            }
            Discard(junction);
            SetActive(building != null && lines.Contains(building) ? building : null);
            wallet.Refund(refund);
            Rewired();
            reason = null;
            return true;
        }

        private readonly long[] spillLoad = new long[HarvestInventory.MaterialSlots];

        /// <summary>What removing a node hands out, per material (added to <paramref name="into"/>).</summary>
        public void AddLoadOf(BeamLine line, int node, long[] into)
        {
            var junction = JunctionOf(line, node);
            if (junction != null && !(line.Branch && line.MastCount == 0)) { AddLoad(junction, into); return; }
            if (EndsWith(line, node))
            {
                AddLoad(line.Chain.Hopper, into);
                AddLoad(line.Chain.Lane, into);
                return;
            }
            if (node == 0)
            {
                AddLoad(line.Chain.Hopper, into);
                if (line.Into != null) AddLoad(line.Chain, line.MastCount - 1, into);
                return;
            }
            AddLoad(line.Chain, node < line.MastCount ? node : line.MastCount - 1, into);
        }

        private static void AddLoad(JunctionMast junction, long[] into)
        {
            AddLoad(junction.Logic.Loop, into);
            BeamLine onward = null;
            foreach (var line in junction.Leaving)
            {
                AddLoad(line.Chain.Hopper, into);
                if (line.MastCount > 0) onward = line;
            }
            if (onward != null) AddLoad(onward.Chain, 0, into);
            else if (junction.Arriving.Count > 0) AddLoad(junction.Arriving[0].Chain, junction.Arriving[0].MastCount - 1, into);
        }

        private static void AddLoad(HarvestInventory from, long[] into)
        {
            for (int m = 1; m < HarvestInventory.MaterialSlots && m < into.Length; m++) into[m] += from.AmountOf((MaterialId)m);
        }

        private static void AddLoad(BeamChain chain, int segment, long[] into)
        {
            for (int i = segment * chain.SlotsPerSegment; i >= 0 && i < (segment + 1) * chain.SlotsPerSegment && i < chain.SlotCount; i++)
                if ((int)chain.Slot(i) > 0 && (int)chain.Slot(i) < into.Length) into[(int)chain.Slot(i)] += chain.SlotVolume(i);
        }

        private static bool Fits(long[] load, HarvestInventory spill)
        {
            long total = 0;
            for (int m = 1; m < load.Length; m++)
            {
                total += load[m];
                if (load[m] > 0 && (spill == null || spill.FreeFor((MaterialId)m) < load[m])) return false;
            }
            return total == 0 || total <= spill.Free;
        }

        private static void MoveAll(HarvestInventory from, HarvestInventory to)
        {
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (from.AmountOf((MaterialId)m) > 0) from.TransferTo(to, (MaterialId)m, from.AmountOf((MaterialId)m));
        }

        /// <summary>Takes the shared last node off an arriving chain; the packets on the way to it go into the spill.</summary>
        private bool LeaveJunction(BeamLine line, HarvestInventory spill)
        {
            int last = line.MastCount;
            if (line.Into == null || !line.Chain.TryRemoveNode(last, spill)) return false;
            line.Into.ForgetInlet(line.Id);
            Release(line);
            Cut(line, last);
            Rewired();
            return true;
        }

        /// <summary>
        /// The mast is the only one between two junctions and the first of them has other ways on: with it the connection
        /// goes. A bare beam from junction to junction would hold both of them in place.
        /// </summary>
        private static bool EndsWith(BeamLine line, int node) =>
            node == 1 && line.Branch && line.Into != null && line.OwnMasts == 1 && line.From.Outlets.Count > 1;

        /// <summary>Removes a chain between two junctions with everything it holds; nothing changes when that does not fit.</summary>
        private bool TryDropConnection(BeamLine line, HarvestInventory spill, out string reason)
        {
            Array.Clear(spillLoad, 0, spillLoad.Length);
            AddLoad(line.Chain.Hopper, spillLoad);
            AddLoad(line.Chain.Lane, spillLoad);
            if (!Fits(spillLoad, spill)) { reason = UI.Localization.Text("beam.spillFull"); return false; }
            var building = Active;
            // The chain is thrown away afterwards, so its slots need no clearing.
            MoveAll(line.Chain.Hopper, spill);
            MoveAll(line.Chain.Lane, spill);
            line.Into.ForgetInlet(line.Id);
            Release(line);
            Discard(line);
            SetActive(building == line ? null : building);
            Rewired();
            reason = null;
            return true;
        }

        /// <summary>What <see cref="TryCut"/> hands out, per material (added to <paramref name="into"/>).</summary>
        public void AddCutLoad(BeamLine line, long[] into)
        {
            if (line?.Into == null) return;
            AddLoad(line.Chain, line.MastCount - 1, into);
            if (line.Branch && line.OwnMasts == 0) AddLoad(line.Chain.Hopper, into);
        }

        /// <summary>
        /// Takes a chain off the junction it ends at; its own masts stay and can go on elsewhere. A bare beam between two
        /// junctions disappears. The content of the last segment goes into <paramref name="spill"/>.
        /// </summary>
        public bool TryCut(BeamLine line, HarvestInventory spill, out string reason)
        {
            if (Replica || line == null || line.Into == null || !lines.Contains(line)) { reason = UI.Localization.Text("build.removeBlocked"); return false; }
            if (line.Branch && line.OwnMasts == 0) return TryDropConnection(line, spill, out reason);
            reason = LeaveJunction(line, spill) ? null : UI.Localization.Text("beam.spillFull");
            if (reason == null && Active == null) SetActive(line);
            return reason == null;
        }

        /// <summary>Link mode: the chain no longer ends at the junction; what was on the way goes into its loop.</summary>
        private bool TryLeaveJunction(BeamLine line)
        {
            Array.Clear(spillLoad, 0, spillLoad.Length);
            AddLoad(line.Chain, line.MastCount - 1, spillLoad);
            return Fits(spillLoad, line.Into.Loop) && LeaveJunction(line, line.Into.Loop);
        }

        /// <summary>Removes a branch that has no mast yet; false when its content does not fit.</summary>
        private bool DropBranch(BeamLine line, HarvestInventory spill)
        {
            if (!line.Chain.TrySpillHopper(spill)) return false;
            var building = Active == line ? null : Active;
            Discard(line);
            SetActive(building);
            Rewired();
            return true;
        }

        /// <summary>Branches the player started and left without a mast disappear.</summary>
        private void DropEmptyBranches()
        {
            var building = Active;
            bool dropped = false;
            for (int l = lines.Count - 1; l >= 0; l--)
            {
                var line = lines[l];
                if (!line.Branch || line.MastCount > 0 || line == building || line.Chain.Hopper.Amount > 0) continue;
                Discard(line);
                dropped = true;
            }
            if (!dropped) return;
            SetActive(building);
            Rewired();
        }

        private void Discard(BeamLine line)
        {
            DestroyLine(line);
            lines.Remove(line);
            foreach (var junction in junctions) junction.Order.Remove(line.Id);
        }

        private void Discard(JunctionMast junction)
        {
            if (junction.Root) Destroy(junction.Root.gameObject);
            endpoints.Remove(junction.Logic);
            junctions.Remove(junction);
        }

        // ------------------------------------------------------------------ tier, place, ground
        /// <summary>Sets the tier of a node; at a junction mast for every chain that shares it.</summary>
        private bool SetNodeTier(BeamLine line, int node, int tier)
        {
            var junction = JunctionOf(line, node);
            if (junction == null) return line.Chain.TrySetTier(node, tier);
            if (!junction.Logic.SetTier(tier)) return false;
            foreach (var other in junction.Arriving) { other.Chain.TrySetTier(other.MastCount, tier); other.LinksDirty = true; other.LayoutRevision++; }
            foreach (var other in junction.Leaving) { other.Chain.TrySetTier(0, tier); other.LinksDirty = true; other.LayoutRevision++; }
            junction.Dirty = true;
            return true;
        }

        private PlacementResult PlanMoveJunction(JunctionMast junction, Vector3 worldTarget, float yaw, Vector3 normal, Vector3 viewer, float reach)
        {
            var request = placement.Request(PlaceableKind.TractorMast, worldTarget, yaw, normal, viewer, reach);
            if (BeamTiers.Hovers(junction.Logic.Tier))
            {
                string problem = HoverPlacement(worldTarget, viewer, reach, ref request, out float height);
                if (problem != null) return PlacementResult.Invalid(problem, height);
            }
            ruleJunction = junction;
            try { return placement.Evaluate(request, nodeRule, junction.Root, true, true); }
            finally { ruleJunction = null; }
        }

        /// <summary>Every neighbour of a moved junction stays in reach of its sender and keeps the spacing.</summary>
        private PlacementResult JunctionMoveRule(PlacementResult result)
        {
            Vector3 position = result.Pose.position;
            foreach (var line in ruleJunction.Arriving)
            {
                float distance = Vector3.Distance(Foot(line, line.MastCount - 1), position);
                if (distance > RangeOf(line.Tier(line.MastCount - 1))) return result.Reject("place.tooFar", distance);
                if (distance < Settings.MinimumSpacing) return result.Reject("place.tooClose");
            }
            foreach (var line in ruleJunction.Leaving)
            {
                if (line.MastCount == 0) continue;
                float distance = Vector3.Distance(position, Foot(line, 1));
                if (distance > RangeOf(ruleJunction.Logic.Tier)) return result.Reject("place.tooFar", distance);
                if (distance < Settings.MinimumSpacing) return result.Reject("place.tooClose");
            }
            return HeightRule(result, PlaceableKind.TractorMast);
        }

        private void MoveJunction(JunctionMast junction, in PlacementResult plan, float yaw)
        {
            junction.Yaw = yaw;
            junction.Foundation = plan.FoundationDepth;
            junction.FallSpeed = 0;
            junction.CheckedTerrain = -1;
            junction.Dirty = true;
            Place(junction, planet.transform.InverseTransformPoint(plan.Pose.position));
            LayoutRevision++;
        }

        /// <summary>Puts the mast and with it the shared node of every chain to a new foot.</summary>
        private void Place(JunctionMast junction, Vector3 local)
        {
            junction.Local = local;
            foreach (var line in junction.Arriving) Share(junction, line, line.MastCount);
            foreach (var line in junction.Leaving) Share(junction, line, 0);
        }

        private static void Share(JunctionMast junction, BeamLine line, int node)
        {
            line.Nodes[node] = junction.Local;
            line.Yaws[node] = junction.Yaw;
            line.Foundations[node] = junction.Foundation;
            line.GeometryDirty = true;
            line.LinksDirty = true;
        }

        /// <summary>Junction masts sink like every other mast; resting ones are re-checked one per step after a terrain change.</summary>
        private void SinkJunctions(PlacementFootprint footprint)
        {
            bool restingChecked = false;
            for (int n = 0; n < junctions.Count; n++)
            {
                int index = (junctionCursor + n) % junctions.Count;
                var junction = junctions[index];
                if (junction.CheckedTerrain == planet.MeshRebuilds) continue;
                if (junction.CheckedTerrain >= 0)
                {
                    if (restingChecked) continue;
                    restingChecked = true;
                    junctionCursor = index + 1;
                }
                junction.CheckedTerrain = planet.MeshRebuilds;
                if (BeamTiers.Hovers(junction.Logic.Tier)) { junction.FallSpeed = 0; continue; }
                Vector3 node = junction.Local;
                if (!Sink(ref node, junction.Yaw, ref junction.FallSpeed, footprint, supportPoints)) continue;
                junction.CheckedTerrain = -1;
                if (junction.Foundation > 0) { junction.Foundation = 0; junction.Dirty = true; LayoutRevision++; }
                Place(junction, node);
            }
        }

        // ------------------------------------------------------------------ look
        private void BuildJunctionProps()
        {
            for (int j = 0; j < junctions.Count; j++)
            {
                var junction = junctions[j];
                Vector3 foot = planet.transform.TransformPoint(junction.Local);
                var rotation = PlacementService.Frame(foot, planet.transform.position, planet.transform.forward, junction.Yaw);
                junction.Logic.InletPosition = foot + Up(foot) * OrbHeight;
                if (!junction.Dirty && junction.Root)
                {
                    if (junction.Root.position != foot || junction.Root.rotation != rotation) junction.Root.SetPositionAndRotation(foot, rotation);
                    continue;
                }
                junction.Dirty = false;
                if (junction.Root) Destroy(junction.Root.gameObject);
                junction.Rings.Clear();
                junction.Motions.Clear();
                var root = junction.Root = new GameObject($"Knotenmast {junction.Id}").transform;
                root.SetParent(transform, false);
                root.SetPositionAndRotation(foot, rotation);
                bool hovers = BeamTiers.Hovers(junction.Logic.Tier);
                if (junction.Foundation > 0 && !hovers)
                    Planets.Grounding.Foundation(root, new Vector2(-.5f, -.5f), new Vector2(.5f, .5f), junction.Foundation, models, finish);
                var kind = hovers ? GameModel.HoverNode : GameModel.TractorMast;
                var model = models ? models.Spawn(kind, root, finish) : null;
                if (model)
                {
                    AddIfFound(junction.Rings, ModelLibrary.Find(model, "Ring"));
                    var table = BeamDeviceMotions.Of(kind);
                    var motion = table != null ? new PartMotion(model, table) : null;
                    if (motion != null && motion.Parts > 0) junction.Motions.Add(motion);
                }
                else FieldProps.Part(root, "Mast", PrimitiveType.Cylinder, Vector3.up * 1.5f, new Vector3(.2f, 1.5f, .2f), MastColor, finish);
                // Switch head until the Blender model of phase 10: a wide plate under the orb and one arm per connection side.
                FieldProps.Part(root, "Weichenkopf", PrimitiveType.Cylinder, Vector3.up * (OrbHeight - .55f), new Vector3(1.5f, .06f, 1.5f),
                    junction.Logic.Water ? WaterBlue : Mint, finish);
                for (int arm = 0; arm < 4; arm++)
                    FieldProps.Part(root, "Weichenarm", PrimitiveType.Cube, Vector3.up * (OrbHeight - .3f) + Quaternion.Euler(0, arm * 90 + 45, 0) * Vector3.forward * .68f,
                        new Vector3(.12f, .5f, .12f), MastColor, finish);
                foreach (var line in junction.Arriving) line.LayoutRevision++;
                foreach (var line in junction.Leaving) line.LayoutRevision++;
            }
        }

        /// <summary>The holding loop as cargo circling around the head; ring and fans run near the viewer.</summary>
        private void RenderJunction(JunctionMast junction)
        {
            if (!junction.Root) return;
            Vector3 orb = junction.Logic.InletPosition;
            float away = viewer ? Vector3.Distance(viewer.position, orb) : 0;
            var loop = junction.Logic.Loop;
            if (cargo != null && loop.Amount > 0 && away < OrbitRange)
            {
                Vector3 up = Up(orb);
                Frame(up, orb, out var side, out var over);
                int piece = 0;
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                {
                    int pieces = BeamCargoRenderer.Pieces(loop.AmountOf((MaterialId)m));
                    for (int k = 0; k < pieces; k++, piece++)
                    {
                        float angle = Time.time * 1.6f + piece * 2.4f;
                        cargo.Add((MaterialId)m, orb + (side * Mathf.Cos(angle) + over * Mathf.Sin(angle)) * 1.05f,
                            Quaternion.Euler(Time.time * 60 + piece * 40, Time.time * 45 + piece * 70, 0), .7f);
                    }
                }
            }
            if (away > LivingBeamRange) return;
            foreach (var ring in junction.Rings) ring.Rotate(0, 90 * Time.deltaTime, 0, Space.Self);
            if (junction.Motions.Count == 0) return;
            deviceSignals[Buildings.BuildingRig.Always] = 1;
            deviceSignals[Buildings.BuildingRig.Power] = junction.Arriving.Count > 0 && junction.Leaving.Count > 0 ? 1 : 0;
            deviceSignals[Buildings.BuildingRig.Work] = loop.Amount > 0 ? 1 : 0;
            deviceSignals[Buildings.BuildingRig.Fill] = loop.Capacity > 0 ? (float)((double)loop.Amount / loop.Capacity) : 0;
            foreach (var motion in junction.Motions) motion.Step(Time.deltaTime, deviceSignals);
        }

        // ------------------------------------------------------------------ save
        private BeamJunctionSnapshot[] CaptureJunctions()
        {
            var state = new BeamJunctionSnapshot[junctions.Count];
            for (int j = 0; j < state.Length; j++)
            {
                var junction = junctions[j];
                var loop = new long[HarvestInventory.MaterialSlots];
                for (int m = 1; m < loop.Length; m++) loop[m] = junction.Logic.Loop.AmountOf((MaterialId)m);
                state[j] = new BeamJunctionSnapshot
                {
                    id = junction.Id, node = junction.Local, yaw = junction.Yaw, foundation = junction.Foundation, tier = junction.Logic.Tier,
                    rule = (int)junction.Logic.Rule, water = junction.Logic.Water, loop = loop, outlets = junction.Order.ToArray()
                };
            }
            return state;
        }

        /// <summary>Junctions come before the chains that name them; standing ones keep their object and model.</summary>
        private void RestoreJunctions(BeamNetworkSnapshot state)
        {
            var incoming = state.junctions ?? Array.Empty<BeamJunctionSnapshot>();
            nextJunction = Math.Max(1, state.nextJunction);
            for (int j = junctions.Count - 1; j >= 0; j--)
            {
                var own = junctions[j];
                if (Array.Exists(incoming, s => s.id == own.Id && s.water == own.Logic.Water)) continue;
                foreach (var line in own.Arriving) if (line.Endpoint == own.Logic) line.Endpoint = null;
                foreach (var line in own.Leaving) if (line.From == own.Logic) line.From = null;
                Discard(own);
                LayoutRevision++;
            }
            foreach (var s in incoming)
            {
                var junction = FindJunction(s.id);
                if (junction == null)
                {
                    junction = new JunctionMast(new BeamJunction(s.id, s.tier, s.water));
                    junctions.Add(junction);
                    endpoints.Add(junction.Logic);
                    LayoutRevision++;
                }
                var logic = junction.Logic;
                if (logic.Tier != s.tier || junction.Foundation != s.foundation) junction.Dirty = true;
                logic.Loop.Empty();
                logic.SetTier(s.tier);
                logic.Rule = (JunctionRule)s.rule;
                for (int m = 1; s.loop != null && m < s.loop.Length && m < HarvestInventory.MaterialSlots; m++)
                    if (s.loop[m] > 0) logic.Loop.TryAdd((MaterialId)m, s.loop[m]);
                if (junction.Local != s.node) { junction.Local = s.node; junction.CheckedTerrain = -1; }
                junction.Yaw = s.yaw;
                junction.Foundation = s.foundation;
                junction.FallSpeed = 0;
                junction.Order.Clear();
                if (s.outlets != null) junction.Order.AddRange(s.outlets);
            }
        }

        /// <summary>
        /// Checks the junctions of a save against its chains and returns how many masts they are, less the shared nodes the
        /// chains counted already.
        /// </summary>
        private static int ValidateJunctions(BeamNetworkSnapshot state, float planetExtent)
        {
            var incoming = state.junctions ?? Array.Empty<BeamJunctionSnapshot>();
            var known = new Dictionary<int, BeamJunctionSnapshot>();
            foreach (var s in incoming)
            {
                if (s == null || s.id <= 0 || s.id >= state.nextJunction || known.ContainsKey(s.id) || !BeamTiers.IsValid(s.tier) ||
                    s.rule < (int)JunctionRule.Even || s.rule > (int)JunctionRule.Overflow || !(s.node.sqrMagnitude < planetExtent * planetExtent * 4) ||
                    !(Mathf.Abs(s.yaw) <= 3600) || !(s.foundation >= 0 && s.foundation < 20))
                    throw new System.IO.InvalidDataException("Ungültiger Knotenmast.");
                known.Add(s.id, s);
                long total = 0, capacity = BeamTiers.StepVolume(s.tier, s.water) * BeamJunction.LoopSteps;
                for (int m = 0; s.loop != null && m < s.loop.Length; m++)
                {
                    if (s.loop[m] < 0 || s.loop[m] > capacity - total || (s.loop[m] > 0 && !HarvestInventory.IsResource((MaterialId)m)))
                        throw new System.IO.InvalidDataException("Ungültige Warteschleife.");
                    total += s.loop[m];
                }
            }
            var arriving = new Dictionary<int, int>();
            var leaving = new Dictionary<int, int>();
            int shared = 0;
            foreach (var line in state.lines)
            {
                if (line.from != 0)
                {
                    if (!known.TryGetValue(line.from, out var start) || !SharesNode(line, 0, start) || (line.feeders != null && line.feeders.Length > 0))
                        throw new System.IO.InvalidDataException("Kette beginnt an keinem Knotenmast.");
                    leaving.TryGetValue(line.from, out int count);
                    leaving[line.from] = count + 1;
                }
                if (!BeamJunction.IsJunction(line.endpoint)) continue;
                int id = line.endpoint - BeamJunction.EndpointBase;
                if (line.nodes.Length < 2 || !known.TryGetValue(id, out var end) || !SharesNode(line, line.nodes.Length - 1, end))
                    throw new System.IO.InvalidDataException("Kette endet an keinem Knotenmast.");
                arriving.TryGetValue(id, out int there);
                arriving[id] = there + 1;
                shared++;
            }
            foreach (int id in known.Keys)
            {
                arriving.TryGetValue(id, out int arrivals);
                leaving.TryGetValue(id, out int leavers);
                if (leavers > BeamJunction.MaxOutlets || arrivals + leavers > BeamJunction.MaxLinks || Circles(state, id))
                    throw new System.IO.InvalidDataException("Ungültige Anschlüsse eines Knotenmasts.");
            }
            return incoming.Length - shared;
        }

        private static bool SharesNode(BeamLineSnapshot line, int node, BeamJunctionSnapshot junction) =>
            line.water == junction.water && (line.nodes[node] - junction.node).sqrMagnitude < .01f &&
            (line.chain.tiers != null && node < line.chain.tiers.Length ? line.chain.tiers[node] : BeamTiers.MkI) == junction.tier;

        /// <summary>A chain that leaves the junction comes back to it over other junctions.</summary>
        private static bool Circles(BeamNetworkSnapshot state, int start)
        {
            var seen = new HashSet<int>();
            var open = new Stack<int>();
            open.Push(start);
            while (open.Count > 0)
            {
                int at = open.Pop();
                foreach (var line in state.lines)
                {
                    if (line.from != at || !BeamJunction.IsJunction(line.endpoint)) continue;
                    int next = line.endpoint - BeamJunction.EndpointBase;
                    if (next == start) return true;
                    if (seen.Add(next)) open.Push(next);
                }
            }
            return false;
        }
    }
}
