using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>How a junction mast hands its material to the chains that leave it. Save and network data: append only.</summary>
    public enum JunctionRule
    {
        /// <summary>Equal volumes to every chain that takes the material; one that is full does not hold the others back.</summary>
        Even = 0,
        /// <summary>The first chain in the order that takes the material, the next ones only get what it leaves.</summary>
        Priority = 1,
        /// <summary>Like <see cref="Even"/>, but the last chain in the order only gets what no other one takes right now.</summary>
        Overflow = 2
    }

    /// <summary>
    /// Fair turns between a few partners (pure): each counts what it moved. Who got less goes first, a partner without
    /// anything to do never holds the others back, and one that returns catches up at most <see cref="Lead"/>.
    /// </summary>
    public sealed class FairShare
    {
        /// <summary>Seconds after its last request in which a partner that got too little still counts as waiting.</summary>
        public const float WaitSeconds = 1.2f;
        /// <summary>Most turns (of the caller's step volume) a partner may catch up.</summary>
        private const int Lead = 8;

        private sealed class Partner
        {
            public int Key;
            public long Score;
            public float Asked = float.NegativeInfinity;
            public bool Short;
        }

        private readonly List<Partner> partners = new List<Partner>(4);

        private Partner Of(int key)
        {
            for (int i = 0; i < partners.Count; i++) if (partners[i].Key == key) return partners[i];
            var added = new Partner { Key = key };
            partners.Add(added);
            return added;
        }

        public void Forget(int key) => partners.RemoveAll(p => p.Key == key);

        public long Score(int key) => Of(key).Score;

        /// <summary>A partner asks for a turn at <paramref name="now"/>; its old arrears are cut to <see cref="Lead"/> steps.</summary>
        public void Ask(int key, float now, long step)
        {
            var own = Of(key);
            long highest = long.MinValue;
            for (int i = 0; i < partners.Count; i++)
                if (partners[i] != own && now - partners[i].Asked <= WaitSeconds) highest = Math.Max(highest, partners[i].Score);
            if (highest > long.MinValue)
                own.Score = Math.Max(own.Score, now - own.Asked > WaitSeconds ? highest : highest - Lead * step);
            own.Asked = now;
        }

        /// <summary>No waiting partner is more than one <paramref name="step"/> behind this one.</summary>
        public bool MayGo(int key, float now, long step)
        {
            var own = Of(key);
            for (int i = 0; i < partners.Count; i++)
            {
                var other = partners[i];
                if (other != own && other.Short && now - other.Asked <= WaitSeconds && own.Score > other.Score + step) return false;
            }
            return true;
        }

        /// <summary>Books a turn: what was moved, and whether the partner wanted more.</summary>
        public void Note(int key, long moved, bool wantedMore)
        {
            var own = Of(key);
            own.Score += Math.Max(0, moved);
            own.Short = wantedMore;
            // Only differences matter: keep the numbers small.
            if (own.Score < long.MaxValue / 4) return;
            long lowest = long.MaxValue;
            for (int i = 0; i < partners.Count; i++) lowest = Math.Min(lowest, partners[i].Score);
            for (int i = 0; i < partners.Count; i++) partners[i].Score -= lowest;
        }
    }

    /// <summary>A chain that leaves a junction, as the junction sees it.</summary>
    public sealed class JunctionOutlet
    {
        /// <summary>Id of the chain.</summary>
        public int Line;
        public HarvestInventory Hopper;
        /// <summary>The chain's target takes the material at all.</summary>
        public Func<MaterialId, bool> Takes;
        /// <summary>How much more of the material the chain may take in now (long.MaxValue = no limit).</summary>
        public Func<MaterialId, long> Room;
    }

    /// <summary>
    /// Junction mast (ENTSCHEIDUNGEN.md #287, #291; pure): chains end at it like at a building and others start from it, so
    /// chains become a network without circles. It has at most <see cref="MaxLinks"/> connections, <see cref="MaxOutlets"/>
    /// of them leaving. It asks backwards for what is wanted: it takes a material only while a chain that leaves it takes it,
    /// and reports the room found there. A small holding loop (<see cref="Loop"/>) lets one waiting material circle while
    /// others pass; a single material may fill only half of it. Every movement is a transfer between real inventories.
    /// </summary>
    public sealed class BeamJunction : IBeamEndpoint
    {
        /// <summary>Junctions share the number space of the chain targets with the buildings: endpoint id = this + junction id.</summary>
        public const int EndpointBase = 1_000_000;
        public const int MaxLinks = 4, MaxOutlets = 3;
        /// <summary>Size of the holding loop in step volumes of the mast's tier.</summary>
        public const int LoopSteps = 4;

        private readonly List<JunctionOutlet> outlets = new List<JunctionOutlet>(MaxOutlets);
        private readonly FairShare arriving = new FairShare(), leaving = new FairShare();
        private readonly Dictionary<int, Inlet> inlets = new Dictionary<int, Inlet>();
        private readonly List<BeamChain> arrivals = new List<BeamChain>(MaxLinks);
        private readonly long[] room = new long[HarvestInventory.MaterialSlots];
        private readonly bool[] tried = new bool[MaxOutlets];
        private int first, wanted;
        private bool asked;
        private float now;

        public BeamJunction(int id, int tier, bool water)
        {
            if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
            Id = id;
            Water = water;
            Loop = new HarvestInventory(BeamTiers.StepVolume(tier, water) * LoopSteps);
            SetTier(tier);
        }

        public int Id { get; }
        public int EndpointId => EndpointBase + Id;
        public static bool IsJunction(int endpointId) => endpointId > EndpointBase;
        public JunctionRule Rule { get; set; }
        public int Tier { get; private set; }
        public bool Water { get; }
        /// <summary>Holding loop: material that waits for its chain.</summary>
        public HarvestInventory Loop { get; }
        public IReadOnlyList<JunctionOutlet> Outlets => outlets;
        /// <summary>World position of the mast's emitter (set by the scene).</summary>
        public Vector3 InletPosition { get; set; }
        public bool Available => true;
        public bool Sorts => false;
        /// <summary>Connections left for arriving chains, the ones already there included.</summary>
        public int MaxInputs => MaxLinks - outlets.Count;
        private long Step => BeamTiers.StepVolume(Tier, Water);

        /// <summary>Changes the tier; refused while the loop holds more than the smaller one could.</summary>
        public bool SetTier(int tier)
        {
            if (!BeamTiers.IsValid(tier)) return false;
            long capacity = BeamTiers.StepVolume(tier, Water) * LoopSteps;
            if (Loop.Amount > capacity) return false;
            if (Loop.Capacity != capacity) Loop.Resize(capacity);
            Tier = tier;
            return true;
        }

        /// <summary>Order of the chains that leave (priority; the last one is the overflow).</summary>
        public void SetOutlets(IReadOnlyList<JunctionOutlet> chains)
        {
            if (chains.Count > MaxOutlets) throw new ArgumentOutOfRangeException(nameof(chains));
            outlets.Clear();
            for (int i = 0; i < chains.Count; i++) outlets.Add(chains[i]);
            asked = false;
        }

        /// <summary>Chains that end here: what they carry is already on its way to the leaving ones (<see cref="Room"/>).</summary>
        public void SetArrivals(IReadOnlyList<BeamChain> chains)
        {
            arrivals.Clear();
            for (int i = 0; i < chains.Count; i++) arrivals.Add(chains[i]);
        }

        public int Arrivals => arrivals.Count;

        /// <summary><see cref="Room"/> already leaves out what is under way in the arriving chains.</summary>
        public bool CountsUnderway => true;

        /// <summary>
        /// New supply step: demand and room are asked again, once per step on first use. The network has no circles, so asking
        /// on through further junctions always ends.
        /// </summary>
        public void Begin(float time)
        {
            now = time;
            asked = false;
        }

        private void Ask()
        {
            if (asked) return;
            asked = true;
            wanted = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                long sum = 0;
                for (int o = 0; o < outlets.Count; o++)
                {
                    if (!outlets[o].Takes(material)) continue;
                    wanted |= 1 << m;
                    long there = Math.Max(0, outlets[o].Room(material));
                    sum = there == long.MaxValue || sum > long.MaxValue - there ? long.MaxValue : sum + there;
                }
                room[m] = sum;
            }
        }

        /// <summary>A chain that leaves this junction takes the material.</summary>
        public bool Takes(MaterialId material)
        {
            if (!HarvestInventory.IsResource(material) || Water != (material == MaterialId.Water)) return false;
            Ask();
            return (wanted & 1 << (int)material) != 0;
        }

        /// <summary>
        /// Room behind this junction for a material: what the leaving chains may take in, less what waits in the loop or is
        /// under way in the arriving chains.
        /// The loop itself is no room, so it stays free for material whose way closed while it was travelling.
        /// </summary>
        public long Room(MaterialId material)
        {
            if (!Takes(material)) return 0;
            long there = room[(int)material];
            if (there == long.MaxValue) return there;
            there -= Loop.AmountOf(material);
            for (int i = 0; i < arrivals.Count; i++) there -= arrivals[i].Hopper.AmountOf(material) + arrivals[i].Lane.AmountOf(material);
            return Math.Max(0, there);
        }

        /// <summary>
        /// The same for a funnel in front of the junction (<see cref="BeamChain.Passage"/>): only what is on the beams is
        /// under way, what lies in the funnels waits for this room.
        /// </summary>
        public long Passage(MaterialId material)
        {
            if (!Takes(material)) return 0;
            long there = room[(int)material];
            if (there == long.MaxValue) return there;
            there -= Loop.AmountOf(material);
            for (int i = 0; i < arrivals.Count; i++) there -= arrivals[i].Lane.AmountOf(material);
            return Math.Max(0, there);
        }

        /// <summary>Volume of one material the loop still takes (half of it at most).</summary>
        public long LoopRoom(MaterialId material) =>
            Math.Max(0, Math.Min(Loop.FreeFor(material), Loop.Capacity / 2 - Loop.AmountOf(material)));

        // ------------------------------------------------------------------ arriving chains
        public IBeamSink Sink => InletOf(0);

        /// <summary>Sink of one arriving chain: the junction must know who asks to take turns fairly.</summary>
        public IBeamSink InletOf(int line)
        {
            if (!inlets.TryGetValue(line, out var inlet)) inlets[line] = inlet = new Inlet(this, line);
            return inlet;
        }

        public void ForgetInlet(int line)
        {
            inlets.Remove(line);
            arriving.Forget(line);
        }

        private sealed class Inlet : IBeamSink
        {
            private readonly BeamJunction junction;
            private readonly int line;

            public Inlet(BeamJunction junction, int line)
            {
                this.junction = junction;
                this.line = line;
            }

            public long Accept(HarvestInventory source, MaterialId material, long volume) => junction.Arrive(line, source, material, volume);
        }

        private long Arrive(int line, HarvestInventory source, MaterialId material, long volume)
        {
            if (source == null || volume <= 0 || Water != (material == MaterialId.Water)) return 0;
            arriving.Ask(line, now, Step);
            long moved = 0;
            if (arriving.MayGo(line, now, Step))
            {
                moved = source.TransferTo(Loop, material, Math.Min(volume, LoopRoom(material)));
                if (moved > 0) Distribute();
                // What just left the loop makes room for the rest of the packet.
                if (moved > 0 && moved < volume)
                {
                    long more = source.TransferTo(Loop, material, Math.Min(volume - moved, LoopRoom(material)));
                    if (more > 0) Distribute();
                    moved += more;
                }
            }
            arriving.Note(line, moved, moved < volume);
            return moved;
        }

        /// <summary>Finale settlement: moves the loop's program materials (null: every resource) out; returns the volume.</summary>
        public long DrainTo(HarvestInventory into, Progression.FreightProgram program)
        {
            long total = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (Loop.AmountOf(material) > 0 && (program == null || program.Contains(material)))
                    total += Loop.TransferTo(into, material, Loop.AmountOf(material));
            }
            return total;
        }

        // ------------------------------------------------------------------ leaving chains
        /// <summary>
        /// Hands the loop's material to the leaving chains by the rule. Every material gets its turn; one nobody takes stays.
        /// Returns the moved volume. No allocation.
        /// </summary>
        public long Distribute()
        {
            if (Loop.Amount == 0 || outlets.Count == 0) return 0;
            long total = 0;
            const int kinds = HarvestInventory.MaterialSlots - 1;
            first = (first + 1) % kinds;
            for (int i = 0; i < kinds; i++)
            {
                var material = (MaterialId)(1 + (first + i) % kinds);
                if (Loop.AmountOf(material) > 0) total += Distribute(material);
            }
            return total;
        }

        private long Distribute(MaterialId material)
        {
            long total = 0;
            for (int o = 0; o < outlets.Count; o++) tried[o] = false;
            while (Loop.AmountOf(material) > 0)
            {
                int best = Next(material);
                if (best < 0) break;
                var outlet = outlets[best];
                long moved = Loop.TransferTo(outlet.Hopper, material, Math.Min(Step, outlet.Room(material)));
                if (moved <= 0) { tried[best] = true; continue; }
                leaving.Note(outlet.Line, moved, false);
                total += moved;
            }
            return total;
        }

        /// <summary>Index of the chain that gets the next portion, or -1.</summary>
        private int Next(MaterialId material)
        {
            int best = -1;
            for (int o = 0; o < outlets.Count; o++)
            {
                var outlet = outlets[o];
                if (tried[o]) continue;
                if (!outlet.Takes(material) || outlet.Room(material) <= 0 || outlet.Hopper.FreeFor(material) <= 0) { tried[o] = true; continue; }
                if (Rule == JunctionRule.Priority) return o;
                // The overflow only serves when no chain before it does.
                if (Rule == JunctionRule.Overflow && o == outlets.Count - 1 && o > 0 && best >= 0) break;
                leaving.Ask(outlet.Line, now, Step);
                if (best < 0 || leaving.Score(outlet.Line) < leaving.Score(outlets[best].Line)) best = o;
            }
            return best;
        }
    }
}
