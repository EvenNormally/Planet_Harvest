using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// What the chains carry, packed for the guests (LOGISTIKNETZ_PLAN.md chapter 12). The layout of the network travels only
    /// when it changes; in between the host sends once per simulation step the chains whose content changed or moved on.
    /// Volumes are exact. A chain in steady flow (same packets one slot further) costs three to four bytes.
    /// <para>Format: number of chain entries, entries, number of junction entries, entries (numbers as varints).
    /// Chain entry: index, flags (1 blocked, 2 hopper, 4 moved on unchanged), step progress (1/255), hopper (count, material,
    /// cm³ …), slots. Slot byte: 0x80 | n = n free slots, else material | 0x10 moved in | 0x20 full packet of its section
    /// (otherwise the volume follows).</para>
    /// </summary>
    public sealed class BeamContentWriter
    {
        private struct Sent
        {
            public ulong Hash;
            public long Step;
            public int Revision, Hopper;
        }

        private static Sent State(BeamChain chain, ulong hash) =>
            new Sent { Hash = hash, Step = chain.Steps, Revision = chain.Revision, Hopper = chain.Hopper.Revision };

        private readonly List<Sent> chains = new List<Sent>(), loops = new List<Sent>();
        private readonly MemoryStream body = new MemoryStream(4096), packet = new MemoryStream(4096);

        /// <summary>The guests got the whole network just now: only what changes from here on is sent.</summary>
        public void Reset(IReadOnlyList<BeamChain> network, IReadOnlyList<HarvestInventory> junctions)
        {
            chains.Clear();
            loops.Clear();
            for (int i = 0; i < network.Count; i++) chains.Add(State(network[i], network[i].ContentHash()));
            for (int i = 0; i < junctions.Count; i++) loops.Add(new Sent { Hash = HashOf(junctions[i]) });
        }

        /// <summary>Everything that changed since the last call as text, or null when nothing did.</summary>
        public string Write(IReadOnlyList<BeamChain> network, IReadOnlyList<HarvestInventory> junctions)
        {
            if (chains.Count != network.Count || loops.Count != junctions.Count) throw new InvalidOperationException("Reset after a change of the layout.");
            int changed = 0;
            packet.SetLength(0);
            body.SetLength(0);
            for (int i = 0; i < network.Count; i++)
            {
                var chain = network[i];
                var sent = chains[i];
                if (sent.Step == chain.Steps && sent.Revision == chain.Revision && sent.Hopper == chain.Hopper.Revision) continue;
                ulong hash = chain.ContentHash();
                bool same = hash == sent.Hash;
                chains[i] = State(chain, hash);
                if (same && !chain.MovedAny) continue;
                changed++;
                WriteNumber(body, i);
                chain.WriteContent(body, same);
            }
            WriteNumber(packet, changed);
            body.WriteTo(packet);
            body.SetLength(0);
            int turned = 0;
            for (int i = 0; i < junctions.Count; i++)
            {
                ulong hash = HashOf(junctions[i]);
                if (hash == loops[i].Hash) continue;
                loops[i] = new Sent { Hash = hash };
                turned++;
                WriteNumber(body, i);
                WriteAmounts(body, junctions[i]);
            }
            if (changed == 0 && turned == 0) return null;
            WriteNumber(packet, turned);
            body.WriteTo(packet);
            return Convert.ToBase64String(packet.GetBuffer(), 0, (int)packet.Length);
        }

        /// <summary>Guest: applies a text of <see cref="Write"/> to the same network. Throws on broken data.</summary>
        public static void Read(string text, IReadOnlyList<BeamChain> network, IReadOnlyList<HarvestInventory> junctions)
        {
            byte[] data;
            try { data = Convert.FromBase64String(text); }
            catch (FormatException) { throw Broken(); }
            int at = 0;
            for (long count = ReadNumber(data, ref at); count > 0; count--)
            {
                long index = ReadNumber(data, ref at);
                if (index >= network.Count) throw Broken();
                network[(int)index].ReadContent(data, ref at);
            }
            for (long count = ReadNumber(data, ref at); count > 0; count--)
            {
                long index = ReadNumber(data, ref at);
                if (index >= junctions.Count) throw Broken();
                ReadAmounts(data, ref at, junctions[(int)index]);
            }
            if (at != data.Length) throw Broken();
        }

        internal static InvalidDataException Broken() => new InvalidDataException("Ungültiger Strahlinhalt.");

        internal static ulong Mix(ulong hash, ulong value) => (hash ^ value) * 1099511628211UL;

        internal static ulong HashOf(HarvestInventory content)
        {
            ulong hash = 14695981039346656037UL;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) hash = Mix(hash, (ulong)content.AmountOf((MaterialId)m));
            return hash;
        }

        internal static void WriteNumber(Stream into, long value)
        {
            var rest = (ulong)value;
            while (rest >= 0x80) { into.WriteByte((byte)(rest | 0x80)); rest >>= 7; }
            into.WriteByte((byte)rest);
        }

        internal static long ReadNumber(byte[] data, ref int at)
        {
            ulong value = 0;
            for (int shift = 0; shift < 63; shift += 7)
            {
                byte part = ReadByte(data, ref at);
                value |= (ulong)(part & 0x7f) << shift;
                if (part < 0x80) return value <= long.MaxValue ? (long)value : throw Broken();
            }
            throw Broken();
        }

        internal static byte ReadByte(byte[] data, ref int at) => at < data.Length ? data[at++] : throw Broken();

        internal static void WriteAmounts(Stream into, HarvestInventory content)
        {
            int kinds = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) if (content.AmountOf((MaterialId)m) > 0) kinds++;
            into.WriteByte((byte)kinds);
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                long amount = content.AmountOf((MaterialId)m);
                if (amount <= 0) continue;
                into.WriteByte((byte)m);
                WriteNumber(into, amount);
            }
        }

        /// <summary>Reads a content; with <paramref name="grow"/> it may be more than the capacity (funnels, #559).</summary>
        internal static void ReadAmounts(byte[] data, ref int at, HarvestInventory content, bool grow = false)
        {
            content.Empty();
            for (int kinds = ReadByte(data, ref at); kinds > 0; kinds--)
            {
                var material = (MaterialId)ReadByte(data, ref at);
                long amount = ReadNumber(data, ref at);
                if (grow && amount > content.Free && amount <= BeamChain.MostContent - content.Amount) content.Fit(content.Amount + amount, 0);
                if (!HarvestInventory.IsResource(material) || amount <= 0 || amount > content.Free) throw Broken();
                content.TryAdd(material, amount);
            }
        }
    }

    public sealed partial class BeamChain
    {
        private const byte BlockedFlag = 1, HopperFlag = 2, SameFlag = 4;
        private const byte MovedBit = 0x10, FullBit = 0x20, FreeRun = 0x80;

        /// <summary>Simulation steps done (not saved).</summary>
        public long Steps => steps;
        /// <summary>Some packet changed its slot in the last step.</summary>
        internal bool MovedAny
        {
            get { for (int i = 0; i < moved.Count; i++) if (moved[i]) return true; return false; }
        }

        /// <summary>Everything a guest shows of the content, except the progress of the step.</summary>
        internal ulong ContentHash()
        {
            ulong hash = BeamContentWriter.HashOf(Hopper);
            hash = BeamContentWriter.Mix(hash, Blocked ? 1UL : 0);
            for (int i = 0; i < slots.Count; i++)
                hash = BeamContentWriter.Mix(hash, ((ulong)volumes[i] << 5) | (ulong)slots[i] << 1 | (moved[i] ? 1UL : 0));
            return hash;
        }

        internal void WriteContent(Stream into, bool same)
        {
            into.WriteByte((byte)((Blocked ? BlockedFlag : 0) | (Hopper.Amount > 0 ? HopperFlag : 0) | (same ? SameFlag : 0)));
            into.WriteByte((byte)Math.Min(255, (int)(StepProgress * 255)));
            if (same) return;
            if (Hopper.Amount > 0) BeamContentWriter.WriteAmounts(into, Hopper);
            for (int i = 0; i < slots.Count; i++)
            {
                if (volumes[i] == 0)
                {
                    int run = 1;
                    while (run < 127 && i + run < slots.Count && volumes[i + run] == 0) run++;
                    into.WriteByte((byte)(FreeRun | run));
                    i += run - 1;
                    continue;
                }
                bool full = volumes[i] == SlotCapacity(i);
                into.WriteByte((byte)((int)slots[i] | (moved[i] ? MovedBit : 0) | (full ? FullBit : 0)));
                if (!full) BeamContentWriter.WriteNumber(into, volumes[i]);
            }
        }

        internal void ReadContent(byte[] data, ref int at)
        {
            byte flags = BeamContentWriter.ReadByte(data, ref at);
            timer = BeamContentWriter.ReadByte(data, ref at) / 256f * StepSeconds;
            Blocked = (flags & BlockedFlag) != 0;
            Revision++;
            if ((flags & SameFlag) != 0) return;
            Hopper.Empty();
            FitHopper();
            if ((flags & HopperFlag) != 0) BeamContentWriter.ReadAmounts(data, ref at, Hopper, true);
            Lane.Empty();
            for (int i = 0; i < slots.Count; i++)
            {
                byte slot = BeamContentWriter.ReadByte(data, ref at);
                if ((slot & FreeRun) != 0)
                {
                    int run = slot & 0x7f;
                    if (run == 0 || i + run > slots.Count) throw BeamContentWriter.Broken();
                    for (int k = 0; k < run; k++) { slots[i + k] = MaterialId.None; volumes[i + k] = 0; moved[i + k] = false; }
                    i += run - 1;
                    continue;
                }
                var material = (MaterialId)(slot & 0x0f);
                long volume = (slot & FullBit) != 0 ? SlotCapacity(i) : BeamContentWriter.ReadNumber(data, ref at);
                if (!HarvestInventory.IsResource(material) || volume <= 0 || !Lane.TryAdd(material, volume)) throw BeamContentWriter.Broken();
                slots[i] = material;
                volumes[i] = volume;
                moved[i] = (slot & MovedBit) != 0;
            }
        }

        /// <summary>Guest: lets the packets glide on to their next slot until the host's next step arrives.</summary>
        public void Coast(float seconds) => timer = Math.Min(timer + Math.Max(0, seconds), StepSeconds * .999f);
    }
}
