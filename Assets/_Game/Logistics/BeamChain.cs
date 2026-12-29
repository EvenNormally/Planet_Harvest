using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Logistics
{
    /// <summary>Receiver at the head of a beam chain. Returns the volume it actually took (at most <c>volume</c>).</summary>
    public interface IBeamSink
    {
        long Accept(HarvestInventory source, MaterialId material, long volume);
    }

    [Serializable]
    public sealed class BeamChainSnapshot
    {
        public int segments;
        /// <summary>Material per slot, index 0 at the hopper.</summary>
        public MaterialId[] slots;
        /// <summary>Hopper contents indexed by <see cref="MaterialId"/>.</summary>
        public long[] hopper;
        public float timer;
        public bool blocked;
        /// <summary>
        /// Volume per slot in cm³ (parallel to <see cref="slots"/>). Null or empty in older saves: every occupied slot
        /// then holds exactly 1 m³.
        /// </summary>
        public long[] volumes;
        /// <summary>
        /// Tier per node (0 = Mk I), index 0 = hopper, k = mast k; length segments + 1. Null or empty in older saves:
        /// every node is Mk I.
        /// </summary>
        public int[] tiers;
    }

    /// <summary>
    /// Tractor-beam transport as pure logic. Material travels as packets through a row of slots; each segment between
    /// two nodes has the same number of slots. Every node (0 = hopper, k = mast k) has a tier (<see cref="BeamTiers"/>)
    /// that applies to what it sends: node k feeds segment k, the last mast hands over to the target. Per step a node
    /// passes at most its tier amount (1 / 4 / 16 m³): the hopper loads slot 0 (a standing packet there is topped up
    /// with the same material), a packet enters the next segment with at most that segment's amount (a 16 m³ packet runs
    /// into a Mk I segment at 1 m³ per step), and the head offers at most the last mast's amount to the sink. The volume
    /// of every packet is held by a real inventory (<see cref="Lane"/>), so material can only move, never appear or
    /// vanish; a slot is free only when its volume is 0. With Mk I everywhere and whole cubic metres this is exactly the
    /// former lump chain. A closed link (out of range) freezes its segment: nothing enters, moves in or leaves it.
    /// </summary>
    public sealed partial class BeamChain
    {
        public const long Lump = HarvestInventory.CubicMetre;
        /// <summary>Seconds the throughput (<see cref="CubicMetresPerMinute"/>) is averaged over.</summary>
        public const float FlowSeconds = 10;
        /// <summary>Steps a node still counts as running at its full amount after it last did.</summary>
        private const int LimitMemory = 3;
        /// <summary>Loads after which a material that fills no whole packet is taken anyway.</summary>
        private const int PatientLoads = 16;
        private const long NeverLimited = long.MinValue / 4;

        private readonly List<MaterialId> slots = new List<MaterialId>();
        private readonly List<long> volumes = new List<long>();
        private readonly List<bool> moved = new List<bool>();
        // Per node (index 0 = hopper): tier, link open (what the node sends), step it last sent its full amount.
        private readonly List<int> tiers = new List<int>();
        private readonly List<bool> links = new List<bool>();
        private readonly List<long> limited = new List<long>();
        private readonly long[] flow;
        private readonly long baseHopper;
        private int flowIndex, flowFilled;
        /// <summary>Material loaded from the hopper last (0 = none yet); not saved.</summary>
        private int lastLoaded;
        /// <summary>Loads each material has been waiting for in the hopper; not saved.</summary>
        private readonly int[] waited = new int[HarvestInventory.MaterialSlots];
        private long flowSum, steps;
        private float timer;

        /// <summary>A water line: every node passes <see cref="BeamTiers.WaterFactor"/> times the volume of a solid line.</summary>
        public bool Water { get; set; }
        /// <summary>
        /// The first node is a mast: without a segment it hands its buffer (<see cref="Hopper"/>) straight to the target at its
        /// own tier's rate. A chain that starts at a funnel or a junction needs at least one segment.
        /// </summary>
        public bool Direct { get; set; }
        public HarvestInventory Hopper { get; }
        /// <summary>
        /// Set for a funnel in front of an endpoint: how much more of a material may leave the hopper for the beam now
        /// (long.MaxValue = no limit). A funnel holds whatever was thrown in (#559), so what the target has no room for waits
        /// here instead of standing in the beam in front of the others. Null = no limit.
        /// </summary>
        public Func<MaterialId, long> Passage { get; set; }
        /// <summary>Holds the volume of all packets currently in the beam.</summary>
        public HarvestInventory Lane { get; }
        public int SlotsPerSegment { get; }
        public float StepSeconds { get; }
        public int Segments => slots.Count / SlotsPerSegment;
        public int SlotCount => slots.Count;
        /// <summary>Hopper plus one per mast; always at least 1.</summary>
        public int NodeCount => tiers.Count;
        public float StepProgress => timer / StepSeconds;
        /// <summary>True when the head packet could not be (fully) delivered on the last step.</summary>
        public bool Blocked { get; private set; }
        public int Revision { get; private set; }
        public long Delivered { get; private set; }
        /// <summary>Material that left the buffer last, None before the first one (picture only; not saved, not replicated).</summary>
        public MaterialId LastLoaded => (MaterialId)lastLoaded;

        public BeamChain(int hopperCubicMetres, int slotsPerSegment, float stepSeconds)
        {
            if (hopperCubicMetres < 1) throw new ArgumentOutOfRangeException(nameof(hopperCubicMetres));
            if (slotsPerSegment < 1) throw new ArgumentOutOfRangeException(nameof(slotsPerSegment));
            if (!(stepSeconds > 0)) throw new ArgumentOutOfRangeException(nameof(stepSeconds));
            SlotsPerSegment = slotsPerSegment;
            StepSeconds = stepSeconds;
            baseHopper = hopperCubicMetres * Lump;
            Hopper = new HarvestInventory(baseHopper);
            Lane = new HarvestInventory(Lump);
            flow = new long[Math.Max(1, (int)Math.Round(FlowSeconds / stepSeconds))];
            InsertNodeEntry(0, BeamTiers.MkI);
        }

        public MaterialId Slot(int index) => slots[index];
        /// <summary>Volume of the packet in a slot (cm³), 0 when free.</summary>
        public long SlotVolume(int index) => volumes[index];
        /// <summary>Largest packet the slot's segment takes in per step (cm³).</summary>
        public long SlotCapacity(int index) => BeamTiers.StepVolume(tiers[index / SlotsPerSegment], Water);
        /// <summary>True if the packet in this slot arrived during the current step (for interpolation).</summary>
        public bool MovedIn(int index) => moved[index];
        public int NodeTier(int node) => tiers[node];
        /// <summary>Volume node <paramref name="node"/> sends per step (cm³).</summary>
        public long StepVolumeOf(int node) => BeamTiers.StepVolume(tiers[node], Water);
        /// <summary>Hopper capacity at a tier (cm³); Mk I is the size this chain was built with.</summary>
        public long HopperCapacityFor(int tier) => BeamTiers.HopperVolume(tier, baseHopper);
        /// <summary>More than the whole planet holds (cm³): the sanity limit of a hopper content in saves and packets.</summary>
        public const long MostContent = 1_000_000_000 * Lump;

        /// <summary>
        /// Takes everything a source holds of a material into the hopper, past the size of its tier (#559). The size only
        /// limits what linked sources hand in; it applies again once the content has drained. Returns the moved volume.
        /// </summary>
        public long TakeIn(HarvestInventory source, MaterialId material)
        {
            long amount = source != null ? Math.Min(source.AmountOf(material), MostContent - Hopper.Amount) : 0;
            if (amount <= 0) return 0;
            Hopper.Fit(Math.Max(HopperCapacityFor(tiers[0]), Hopper.Amount + amount), 0);
            long moved = source.TransferTo(Hopper, material, amount);
            FitHopper();
            return moved;
        }

        /// <summary>The hopper has the size of its tier, or that of its content while it holds more.</summary>
        private void FitHopper() => Hopper.Fit(HopperCapacityFor(tiers[0]), 0);
        /// <summary>Volume of all packets in the beam (cm³).</summary>
        public long Volume => Lane.Amount;

        public int LumpCount
        {
            get { int count = 0; foreach (var slot in slots) if (slot != MaterialId.None) count++; return count; }
        }

        // ------------------------------------------------------------------ layout
        public void AddSegment() => AddSegment(BeamTiers.MkI);

        /// <summary>Appends a mast of <paramref name="tier"/>; the former last node now sends the new segment.</summary>
        public void AddSegment(int tier)
        {
            if (!BeamTiers.IsValid(tier)) throw new ArgumentOutOfRangeException(nameof(tier));
            InsertSlots(slots.Count);
            // The former last node handed over to the target; its link now describes the fresh segment.
            links[links.Count - 1] = true;
            InsertNodeEntry(tiers.Count, tier);
            ResizeLane();
            Revision++;
        }

        /// <summary>
        /// Inserts a mast of <paramref name="tier"/> as node <paramref name="node"/> (1 … masts + 1) between node − 1 and
        /// the former node <paramref name="node"/>. The packets of segment node − 1 stay; the new mast sends a new, empty
        /// segment.
        /// </summary>
        public void InsertNode(int node, int tier)
        {
            if (node < 1 || node > Segments + 1) throw new ArgumentOutOfRangeException(nameof(node));
            if (!BeamTiers.IsValid(tier)) throw new ArgumentOutOfRangeException(nameof(tier));
            if (node == Segments + 1) { AddSegment(tier); return; }
            InsertSlots(node * SlotsPerSegment);
            InsertNodeEntry(node, tier);
            ResizeLane();
            Revision++;
        }

        /// <summary>Removes the last segment if it carries no packet.</summary>
        public bool TryRemoveSegment()
        {
            if (Segments == 0) return false;
            int start = slots.Count - SlotsPerSegment;
            for (int i = start; i < slots.Count; i++) if (volumes[i] != 0) return false;
            RemoveSlots(start);
            RemoveNodeEntry(tiers.Count - 1);
            ResizeLane();
            Revision++;
            return true;
        }

        /// <summary>
        /// Removes mast <paramref name="node"/> (1 … masts) anywhere in the chain. The segment it sends (for the last
        /// mast: the segment it receives) disappears; its packets first move into <paramref name="spill"/> (the caller's
        /// catch container). Fails without any change when the packets do not fit (or <paramref name="spill"/> is null
        /// and the segment is not empty). The neighbours are joined; the caller re-judges the joined link's range.
        /// </summary>
        public bool TryRemoveNode(int node, HarvestInventory spill)
        {
            int masts = Segments;
            if (node < 1 || node > masts) return false;
            int segment = node < masts ? node : masts - 1;
            int start = segment * SlotsPerSegment;
            if (!Spill(start, SlotsPerSegment, spill)) return false;
            RemoveSlots(start);
            RemoveNodeEntry(node);
            ResizeLane();
            Revision++;
            return true;
        }

        /// <summary>
        /// Removes the first node; the next mast takes its place and keeps the buffer. The packets of the first segment move
        /// into <paramref name="spill"/>. Fails without any change when they do not fit, or when the buffer content does not
        /// fit the buffer of the next mast's tier.
        /// </summary>
        public bool TryRemoveFirst(HarvestInventory spill)
        {
            if (Segments == 0) return false;
            long capacity = HopperCapacityFor(tiers[1]);
            if (capacity < Hopper.Amount || !Spill(0, SlotsPerSegment, spill)) return false;
            RemoveSlots(0);
            RemoveNodeEntry(0);
            if (capacity != Hopper.Capacity) Hopper.Resize(capacity);
            ResizeLane();
            Revision++;
            return true;
        }

        /// <summary>
        /// Splits the chain at mast <paramref name="node"/> (a branch grows there): the segments from that mast on move with
        /// their packets into <paramref name="tail"/>, a fresh chain whose first node is the same mast. Nothing is spilled;
        /// this chain now ends at the mast.
        /// </summary>
        public void SplitInto(int node, BeamChain tail)
        {
            if (node < 1 || node > Segments) throw new ArgumentOutOfRangeException(nameof(node));
            if (tail == null || tail.Segments != 0 || tail.Hopper.Amount != 0 || tail.SlotsPerSegment != SlotsPerSegment)
                throw new ArgumentException("Die neue Kette muss leer sein.", nameof(tail));
            int start = node * SlotsPerSegment;
            tail.Water = Water;
            tail.TrySetTier(0, tiers[node]);
            tail.links[0] = links[node];
            for (int k = node + 1; k < tiers.Count; k++)
            {
                tail.InsertNodeEntry(k - node, tiers[k]);
                tail.links[k - node] = links[k];
            }
            for (int i = start; i < slots.Count; i++)
            {
                tail.slots.Add(slots[i]);
                tail.volumes.Add(volumes[i]);
                tail.moved.Add(moved[i]);
            }
            tail.ResizeLane();
            for (int i = start; i < slots.Count; i++)
                if (volumes[i] > 0) Lane.TransferTo(tail.Lane, slots[i], volumes[i]);
            slots.RemoveRange(start, slots.Count - start);
            volumes.RemoveRange(start, volumes.Count - start);
            moved.RemoveRange(start, moved.Count - start);
            while (tiers.Count > node + 1) RemoveNodeEntry(tiers.Count - 1);
            links[node] = true;
            ResizeLane();
            tail.timer = timer;
            tail.Blocked = Blocked;
            Blocked = false;
            Revision++;
            tail.Revision++;
        }

        /// <summary>
        /// Joins a chain that starts at this chain's last mast (the reverse of <see cref="SplitInto"/>): its segments and
        /// packets move here. Its hopper must be empty; <paramref name="tail"/> is empty afterwards.
        /// </summary>
        public void Append(BeamChain tail)
        {
            if (tail == null || tail == this || Segments == 0 || tail.SlotsPerSegment != SlotsPerSegment)
                throw new ArgumentException("Diese Ketten passen nicht aneinander.", nameof(tail));
            if (tail.Hopper.Amount != 0) throw new InvalidOperationException("Der Eingang der zweiten Kette muss leer sein.");
            int at = Segments;
            links[at] = tail.links[0];
            for (int k = 1; k < tail.tiers.Count; k++)
            {
                InsertNodeEntry(at + k, tail.tiers[k]);
                links[at + k] = tail.links[k];
            }
            slots.AddRange(tail.slots);
            volumes.AddRange(tail.volumes);
            moved.AddRange(tail.moved);
            ResizeLane();
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (tail.Lane.AmountOf((MaterialId)m) > 0) tail.Lane.TransferTo(Lane, (MaterialId)m, tail.Lane.AmountOf((MaterialId)m));
            Blocked = tail.Blocked;
            tail.slots.Clear();
            tail.volumes.Clear();
            tail.moved.Clear();
            while (tail.tiers.Count > 1) tail.RemoveNodeEntry(tail.tiers.Count - 1);
            Revision++;
            tail.Revision++;
        }

        /// <summary>
        /// Turns the chain around: the last mast becomes the first node. Every packet stays in its place and every tier at its
        /// node. False (nothing changed) when the hopper content does not fit the hopper at the new beginning.
        /// </summary>
        public bool TryReverse()
        {
            if (Segments == 0) return false;
            long capacity = HopperCapacityFor(tiers[tiers.Count - 1]);
            if (capacity < Hopper.Amount) return false;
            Hopper.Resize(capacity);
            tiers.Reverse();
            slots.Reverse();
            volumes.Reverse();
            for (int i = 0; i < moved.Count; i++) moved[i] = false;
            for (int k = 0; k < links.Count; k++) { links[k] = true; limited[k] = NeverLimited; }
            Blocked = false;
            ResetFlow();
            Revision++;
            return true;
        }

        /// <summary>Moves the whole hopper content into <paramref name="spill"/>; all or nothing.</summary>
        public bool TrySpillHopper(HarvestInventory spill)
        {
            long total = Hopper.Amount;
            if (total == 0) return true;
            if (spill == null || total > spill.Free) return false;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (Hopper.AmountOf((MaterialId)m) > 0 && spill.FreeFor((MaterialId)m) <= 0) return false;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                long amount = Hopper.AmountOf((MaterialId)m);
                if (amount > 0) Hopper.TransferTo(spill, (MaterialId)m, amount);
            }
            Revision++;
            return Hopper.Amount == 0;
        }

        /// <summary>
        /// Sets a node's tier (upgrade). Packets stay in their slots; the slots take in more from then on. The hopper
        /// grows with its tier, also while it holds more than that; a lower tier is refused when the content does not fit it.
        /// </summary>
        public bool TrySetTier(int node, int tier)
        {
            if (node < 0 || node >= tiers.Count || !BeamTiers.IsValid(tier)) return false;
            if (tiers[node] == tier) return true;
            if (node == 0)
            {
                long capacity = HopperCapacityFor(tier);
                if (tier < tiers[0] && capacity < Hopper.Amount) return false;
                Hopper.Fit(capacity, 0);
            }
            tiers[node] = tier;
            Revision++;
            return true;
        }

        /// <summary>Whether what node <paramref name="link"/> sends (segment, or the hand-over for the last mast) is in range.</summary>
        public bool IsLinkOpen(int link) => links[link];

        /// <summary>
        /// Opens or closes what node <paramref name="link"/> sends: segment <paramref name="link"/>, or for the last mast
        /// (<paramref name="link"/> = <see cref="Segments"/>) the hand-over to the target. Over a closed link nothing
        /// passes; packets in that segment freeze, the part before it backs up, the part behind it runs empty.
        /// </summary>
        public void SetLinkOpen(int link, bool open)
        {
            if (links[link] == open) return;
            links[link] = open;
            Revision++;
        }

        /// <summary>First closed link from the hopper on, -1 when every link is open.</summary>
        public int FirstClosedLink
        {
            get
            {
                if (Segments == 0 && !Direct) return -1;
                for (int k = 0; k < links.Count; k++) if (!links[k]) return k;
                return -1;
            }
        }

        // ------------------------------------------------------------------ simulation
        public void Advance(float seconds, IBeamSink sink)
        {
            if (!(seconds > 0) || float.IsInfinity(seconds)) return;
            timer += seconds;
            while (timer >= StepSeconds)
            {
                timer -= StepSeconds;
                Step(sink);
            }
        }

        private void Step(IBeamSink sink)
        {
            steps++;
            for (int i = 0; i < moved.Count; i++) moved[i] = false;
            int last = slots.Count - 1;
            if (last < 0)
            {
                RecordFlow(Direct ? HandOver(sink) : 0);
                return;
            }
            Blocked = false;
            int head = tiers.Count - 1;
            long delivered = 0;
            if (volumes[last] > 0)
            {
                long cap = BeamTiers.StepVolume(tiers[head], Water);
                long offer = Math.Min(volumes[last], cap);
                long taken = 0;
                if (sink != null && links[head] && links[head - 1]) taken = sink.Accept(Lane, slots[last], offer);
                if (taken < 0) taken = 0;
                volumes[last] -= taken;
                Delivered += taken;
                delivered = taken;
                if (volumes[last] == 0) slots[last] = MaterialId.None;
                if (taken < offer) Blocked = true;
                else if (taken == cap) MarkLimited(head);
            }
            int perSegment = SlotsPerSegment;
            for (int i = last - 1; i >= 0; i--)
            {
                if (volumes[i] == 0 || volumes[i + 1] != 0) continue;
                int segment = i / perSegment;
                if (!links[segment]) continue;
                int next = (i + 1) / perSegment;
                if (next == segment)
                {
                    slots[i + 1] = slots[i];
                    volumes[i + 1] = volumes[i];
                    slots[i] = MaterialId.None;
                    volumes[i] = 0;
                    moved[i + 1] = true;
                    continue;
                }
                // Into the next segment: at most what its sending node passes per step; the rest waits.
                if (!links[next]) continue;
                long cap = BeamTiers.StepVolume(tiers[next], Water);
                long amount = Math.Min(volumes[i], cap);
                slots[i + 1] = slots[i];
                volumes[i + 1] = amount;
                volumes[i] -= amount;
                if (volumes[i] == 0) slots[i] = MaterialId.None;
                moved[i + 1] = true;
                if (amount == cap) MarkLimited(next);
            }
            if (links[0])
            {
                long cap = BeamTiers.StepVolume(tiers[0], Water);
                if (volumes[0] == 0)
                {
                    var material = NextToLoad(cap);
                    long loaded = material == MaterialId.None ? 0
                        : Hopper.TransferTo(Lane, material, Math.Min(Math.Min(Hopper.AmountOf(material), cap), PassageOf(material)));
                    if (loaded > 0)
                    {
                        lastLoaded = (int)material;
                        waited[lastLoaded] = 0;
                        slots[0] = material;
                        volumes[0] = loaded;
                        moved[0] = true;
                        if (loaded == cap) MarkLimited(0);
                    }
                    // Nothing of the content may go on and nothing is under way: the target is what the chain waits for.
                    else if (Passage != null && Hopper.Amount > 0 && Lane.Amount == 0) Blocked = true;
                }
                else if (volumes[0] < cap) volumes[0] += Hopper.TransferTo(Lane, slots[0], Math.Min(cap - volumes[0], PassageOf(slots[0])));
            }
            FitHopper();
            RecordFlow(delivered);
            Revision++;
        }

        /// <summary>
        /// Step of a single mast: one packet of one material goes from the buffer straight to the target. A material the target
        /// refuses does not stand in the way of the others. Returns the delivered volume.
        /// </summary>
        private long HandOver(IBeamSink sink)
        {
            bool before = Blocked;
            Blocked = false;
            if (Hopper.Amount == 0)
            {
                if (before) Revision++;
                return 0;
            }
            long cap = BeamTiers.StepVolume(tiers[0], Water), taken = 0;
            const int kinds = HarvestInventory.MaterialSlots - 1;
            int first = (int)NextToLoad(cap);
            // The usual order first; only when that material is refused, every other one in turn.
            for (int i = 0; i < kinds && sink != null && links[0]; i++)
            {
                int m = 1 + (first - 1 + i) % kinds;
                long offer = Math.Min(Hopper.AmountOf((MaterialId)m), cap);
                if (offer <= 0) continue;
                taken = Math.Max(0, sink.Accept(Hopper, (MaterialId)m, offer));
                if (taken == 0) continue;
                lastLoaded = m;
                waited[m] = 0;
                Blocked = taken < offer;
                if (taken == cap) MarkLimited(0);
                break;
            }
            if (taken == 0) Blocked = true;
            Delivered += taken;
            if (taken > 0 || Blocked != before) Revision++;
            return taken;
        }

        /// <summary>
        /// Material the hopper loads next (#288, E12): the waiting materials take turns, those that fill a whole packet first,
        /// so a thin stream does not waste the beam; after <see cref="PatientLoads"/> loads a small rest goes anyway.
        /// </summary>
        private MaterialId NextToLoad(long cap)
        {
            const int kinds = HarvestInventory.MaterialSlots - 1;
            int patient = 0, full = 0, any = 0;
            for (int i = 0; i < kinds; i++)
            {
                int m = 1 + (lastLoaded + i) % kinds;
                long available = Hopper.AmountOf((MaterialId)m);
                if (available <= 0) { waited[m] = 0; continue; }
                if (Passage != null && Passage((MaterialId)m) <= 0) continue;
                if (++waited[m] > PatientLoads && (patient == 0 || waited[m] > waited[patient])) patient = m;
                if (full == 0 && available >= cap) full = m;
                if (any == 0) any = m;
            }
            return (MaterialId)(patient != 0 ? patient : full != 0 ? full : any);
        }

        private long PassageOf(MaterialId material) => Passage != null ? Math.Max(0, Passage(material)) : long.MaxValue;

        private void MarkLimited(int node) => limited[node] = steps;

        private void RecordFlow(long delivered)
        {
            flowSum -= flow[flowIndex];
            flow[flowIndex] = delivered;
            flowSum += delivered;
            flowIndex = (flowIndex + 1) % flow.Length;
            if (flowFilled < flow.Length) flowFilled++;
        }

        private void ResetFlow()
        {
            Array.Clear(flow, 0, flow.Length);
            flowIndex = flowFilled = 0;
            flowSum = 0;
        }

        // ------------------------------------------------------------------ evaluation (HUD)
        /// <summary>Delivered volume per minute (m³/min), averaged over the last <see cref="FlowSeconds"/> of steps.</summary>
        public float CubicMetresPerMinute =>
            flowFilled == 0 ? 0 : (float)((double)flowSum / Lump / (flowFilled * (double)StepSeconds) * 60);

        /// <summary>
        /// What limits the chain: a closed link (<see cref="BeamBottleneck.Interrupted"/>, node = sender of the broken
        /// piece), a refusing target (<see cref="BeamBottleneck.Target"/>, node = last mast), the node with the smallest
        /// amount among those that sent their full amount in the last steps (<see cref="BeamBottleneck.Section"/>), or no
        /// limit inside the chain (<see cref="BeamBottleneck.NoInflow"/>). Pure, no allocation.
        /// </summary>
        public BeamBottleneck FindBottleneck(out int node)
        {
            node = -1;
            int masts = Segments;
            if (masts == 0 && !Direct) return BeamBottleneck.None;
            for (int k = 0; k <= masts; k++)
                if (!links[k]) { node = k; return BeamBottleneck.Interrupted; }
            if (Blocked) { node = masts; return BeamBottleneck.Target; }
            long smallest = long.MaxValue;
            for (int k = 0; k <= masts; k++)
            {
                if (steps - limited[k] >= LimitMemory) continue;
                long cap = BeamTiers.StepVolume(tiers[k], Water);
                if (cap < smallest) { smallest = cap; node = k; }
            }
            if (node >= 0) return BeamBottleneck.Section;
            node = 0;
            return BeamBottleneck.NoInflow;
        }

        /// <summary>Volume waiting before the bottleneck, hopper included (cm³); 0 when the chain is not limited inside.</summary>
        public long Backlog
        {
            get
            {
                var kind = FindBottleneck(out int node);
                int end;
                switch (kind)
                {
                    case BeamBottleneck.Section: end = node * SlotsPerSegment; break;
                    case BeamBottleneck.Target: end = slots.Count; break;
                    case BeamBottleneck.Interrupted: end = (node + 1) * SlotsPerSegment; break;
                    default: return 0;
                }
                if (end > slots.Count) end = slots.Count;
                long volume = Hopper.Amount;
                for (int i = 0; i < end; i++) volume += volumes[i];
                return volume;
            }
        }

        // ------------------------------------------------------------------ helpers
        private void InsertSlots(int at)
        {
            for (int i = 0; i < SlotsPerSegment; i++)
            {
                slots.Insert(at, MaterialId.None);
                volumes.Insert(at, 0);
                moved.Insert(at, false);
            }
        }

        private void RemoveSlots(int start)
        {
            slots.RemoveRange(start, SlotsPerSegment);
            volumes.RemoveRange(start, SlotsPerSegment);
            moved.RemoveRange(start, SlotsPerSegment);
        }

        private void InsertNodeEntry(int node, int tier)
        {
            tiers.Insert(node, tier);
            links.Insert(node, true);
            limited.Insert(node, NeverLimited);
        }

        private void RemoveNodeEntry(int node)
        {
            tiers.RemoveAt(node);
            links.RemoveAt(node);
            limited.RemoveAt(node);
        }

        private static long LaneCapacity(int slotCount) => Math.Max(Lump, slotCount * BeamTiers.MaxStepVolumeOf(MaterialId.Water));

        private void ResizeLane() => Lane.Resize(LaneCapacity(slots.Count));

        /// <summary>Moves the packets of <paramref name="count"/> slots from <paramref name="start"/> into a container.</summary>
        private bool Spill(int start, int count, HarvestInventory spill)
        {
            long total = 0;
            for (int i = start; i < start + count; i++) total += volumes[i];
            if (total == 0) return true;
            if (spill == null || total > spill.Free) return false;
            for (int i = start; i < start + count; i++)
                if (volumes[i] > 0 && spill.FreeFor(slots[i]) <= 0) return false;
            for (int i = start; i < start + count; i++)
            {
                if (volumes[i] == 0) continue;
                volumes[i] -= Lane.TransferTo(spill, slots[i], volumes[i]);
                if (volumes[i] == 0) slots[i] = MaterialId.None;
                else
                {
                    // Cannot happen after the checks above; the rest stays in its slot (nothing is lost).
                    Revision++;
                    return false;
                }
            }
            Revision++;
            return true;
        }

        private static bool HasValues<T>(T[] values) => values != null && values.Length > 0;

        // ------------------------------------------------------------------ finale settlement
        /// <summary>
        /// Finale settlement (Plan §8 F1): moves every packet in the beam and the hopper content whose material is in
        /// <paramref name="program"/> (null: every resource) into <paramref name="into"/>; packets and hopper content of
        /// other materials stay where they are. A packet that does not fit completely keeps its rest in its slot, so
        /// nothing is lost. Returns the moved volume (cm³).
        /// </summary>
        public long DrainTo(HarvestInventory into, FreightProgram program)
        {
            if (into == null) return 0;
            long moved = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                long volume = volumes[i];
                if (volume <= 0) continue;
                var material = slots[i];
                if (!Settles(program, material)) continue;
                long taken = Lane.TransferTo(into, material, volume);
                volumes[i] -= taken;
                moved += taken;
                if (volumes[i] == 0) slots[i] = MaterialId.None;
            }
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                long amount = Hopper.AmountOf(material);
                if (amount <= 0 || !Settles(program, material)) continue;
                moved += Hopper.TransferTo(into, material, amount);
            }
            if (moved > 0)
            {
                Blocked = false;
                Revision++;
            }
            return moved;
        }

        private static bool Settles(FreightProgram program, MaterialId material) =>
            program != null ? program.Contains(material) : HarvestInventory.IsResource(material);

        // ------------------------------------------------------------------ save
        public BeamChainSnapshot Capture()
        {
            var state = new BeamChainSnapshot
            {
                segments = Segments, slots = slots.ToArray(), hopper = new long[HarvestInventory.MaterialSlots],
                timer = timer, blocked = Blocked, volumes = volumes.ToArray(), tiers = tiers.ToArray()
            };
            for (int m = 0; m < state.hopper.Length; m++) state.hopper[m] = Hopper.AmountOf((MaterialId)m);
            return state;
        }

        public void Restore(BeamChainSnapshot state)
        {
            Validate(state, SlotsPerSegment, StepSeconds);
            bool hasVolumes = HasValues(state.volumes), hasTiers = HasValues(state.tiers);
            slots.Clear();
            volumes.Clear();
            moved.Clear();
            tiers.Clear();
            links.Clear();
            limited.Clear();
            for (int node = 0; node <= state.segments; node++) InsertNodeEntry(node, hasTiers ? state.tiers[node] : BeamTiers.MkI);
            Hopper.Empty();
            Hopper.Resize(HopperCapacityFor(tiers[0]));
            Lane.Empty();
            Lane.Resize(LaneCapacity(state.slots.Length));
            for (int i = 0; i < state.slots.Length; i++)
            {
                var slot = state.slots[i];
                long volume = slot == MaterialId.None ? 0 : hasVolumes ? state.volumes[i] : Lump;
                slots.Add(slot);
                volumes.Add(volume);
                moved.Add(false);
                if (volume > 0) Lane.TryAdd(slot, volume);
            }
            long content = 0;
            foreach (long amount in state.hopper) content += amount;
            Hopper.Fit(Math.Max(Hopper.Capacity, content), 0);
            for (int m = 1; m < state.hopper.Length; m++)
                if (state.hopper[m] > 0) Hopper.TryAdd((MaterialId)m, state.hopper[m]);
            timer = state.timer;
            Blocked = state.blocked;
            ResetFlow();
            Revision++;
        }

        /// <summary>
        /// Checks a snapshot. The hopper may hold more than the size of its tier: a funnel takes whatever is thrown in
        /// (#559). Volumes and tiers are optional (older saves).
        /// </summary>
        public static void Validate(BeamChainSnapshot state, int slotsPerSegment, float stepSeconds)
        {
            if (state?.slots == null || state.hopper == null || state.hopper.Length != HarvestInventory.MaterialSlots ||
                state.segments < 0 || state.slots.Length != state.segments * slotsPerSegment ||
                !(state.timer >= 0 && state.timer < stepSeconds) || state.hopper[0] != 0)
                throw new System.IO.InvalidDataException("Ungültiger Traktorstrahl.");
            bool hasTiers = HasValues(state.tiers);
            if (hasTiers)
            {
                if (state.tiers.Length != state.segments + 1) throw new System.IO.InvalidDataException("Ungültige Strahlstufen.");
                foreach (int tier in state.tiers)
                    if (!BeamTiers.IsValid(tier)) throw new System.IO.InvalidDataException("Ungültige Strahlstufe.");
            }
            long total = 0;
            foreach (long amount in state.hopper)
            {
                if (amount < 0 || amount > MostContent - total) throw new System.IO.InvalidDataException("Ungültiger Trichterinhalt.");
                total += amount;
            }
            bool hasVolumes = HasValues(state.volumes);
            if (hasVolumes && state.volumes.Length != state.slots.Length) throw new System.IO.InvalidDataException("Ungültige Paketvolumen.");
            for (int i = 0; i < state.slots.Length; i++)
            {
                var slot = state.slots[i];
                if (slot != MaterialId.None && !HarvestInventory.IsResource(slot))
                    throw new System.IO.InvalidDataException("Ungültiger Materialklumpen.");
                if (!hasVolumes) continue;
                long volume = state.volumes[i];
                if (slot == MaterialId.None ? volume != 0 : volume <= 0 || volume > BeamTiers.MaxStepVolumeOf(slot))
                    throw new System.IO.InvalidDataException("Ungültiges Paketvolumen.");
            }
        }

        /// <summary>Volume of a slot in a snapshot: its stored volume, or 1 m³ per occupied slot in older saves.</summary>
        public static long SlotVolume(BeamChainSnapshot state, int index)
        {
            if (state?.slots == null || state.slots[index] == MaterialId.None) return 0;
            return HasValues(state.volumes) && state.volumes.Length == state.slots.Length ? state.volumes[index] : Lump;
        }

        /// <summary>Volume of one material held by hopper and beam, for the material balance.</summary>
        public static long Holding(BeamChainSnapshot state, MaterialId material)
        {
            // JsonUtility turns an absent chain into an empty object (no hopper, no slots): it holds nothing.
            if (state?.hopper == null || state.slots == null || (int)material >= state.hopper.Length) return 0;
            long volume = state.hopper[(int)material];
            for (int i = 0; i < state.slots.Length; i++)
                if (state.slots[i] == material) volume += SlotVolume(state, i);
            return volume;
        }
    }
}
