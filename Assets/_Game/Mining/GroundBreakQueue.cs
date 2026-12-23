using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>A mined cell whose hole has just become visible.</summary>
    public readonly struct BrokenCell
    {
        public readonly Vector3Int Cell;
        public readonly MaterialId Material;
        public readonly BreakSource Source;

        public BrokenCell(Vector3Int cell, MaterialId material, in BreakSource source)
        {
            Cell = cell;
            Material = material;
            Source = source;
        }
    }

    /// <summary>
    /// Mined cells between their removal and the moment their chunk shows the hole (pure logic, fixed size, nothing is
    /// allocated while digging). The planet asks <see cref="Pick"/> for every removed cell, stores the sampled ones by
    /// chunk and calls <see cref="Release"/> when the new mesh of a chunk is on screen. It also carries the notes of the
    /// co-op: the host collects them (<see cref="Noting"/>), a guest looks incoming cells up in them (<see cref="Expect"/>).
    /// Effect only: nothing here decides whether or when a cell is removed.
    /// </summary>
    public sealed class GroundBreakQueue
    {
        public const int Capacity = 2048;
        /// <summary>Breaks one network update can describe; further ones crumble on the guests.</summary>
        public const int MostNotes = 12;
        private const int MostExpected = 24;

        private readonly BrokenCell[] cells = new BrokenCell[Capacity];
        /// <summary>Next cell of the same chunk or next free place (-1 = last).</summary>
        private readonly int[] next = new int[Capacity];
        private readonly Dictionary<Vector3Int, int> heads = new Dictionary<Vector3Int, int>(256);
        private int free;
        private Vector3 eye;
        private float reach;

        private readonly BreakNote[] notes = new BreakNote[MostNotes];
        private int noteCount;
        private bool noting;
        private readonly BreakNote[] expected = new BreakNote[MostExpected];
        private readonly float[] until = new float[MostExpected];
        private int nextExpected;
        private float expectedUntil = float.NegativeInfinity;

        /// <summary>Receives the cells at the moment their hole shows; null = no effects at all.</summary>
        public Action<BrokenCell> Shown;

        /// <summary>Cells waiting for their chunk (tests, diagnostics).</summary>
        public int Waiting { get; private set; }

        public GroundBreakQueue() => Reset();

        private void Reset()
        {
            for (int i = 0; i < Capacity; i++) next[i] = i + 1 < Capacity ? i + 1 : -1;
            free = 0;
            heads.Clear();
            Waiting = 0;
        }

        /// <summary>Where the camera is (cell units) and how far breaks are shown; 0 = nowhere.</summary>
        public void Watch(Vector3 position, float distance)
        {
            eye = position;
            reach = distance;
        }

        /// <summary>
        /// Called for every removed cell: true if it gets pieces. <paramref name="chosen"/> is the source to use: the
        /// given one, or for unknown sources (<see cref="BreakStyle.Crumble"/>) an expected break the cell lies in.
        /// </summary>
        public bool Pick(Vector3Int cell, in BreakSource source, float now, out BreakSource chosen)
        {
            chosen = source;
            if (source.Style == BreakStyle.Crumble && now < expectedUntil) Look(cell, now, ref chosen);
            if (noting) Note(cell, chosen);
            if (Shown == null || !(reach > 0)) return false;
            if (((Vector3)cell - eye).sqrMagnitude > reach * reach) return false;
            return GroundBreak.Sampled(cell, chosen);
        }

        /// <summary>Keeps a picked cell until its chunk shows; dropped when the buffer is full.</summary>
        public void Add(Vector3Int chunk, Vector3Int cell, MaterialId material, in BreakSource source)
        {
            if (free < 0 || material == MaterialId.None) return;
            int slot = free;
            free = next[slot];
            cells[slot] = new BrokenCell(cell, material, source);
            next[slot] = heads.TryGetValue(chunk, out int head) ? head : -1;
            heads[chunk] = slot;
            Waiting++;
        }

        /// <summary>The chunk shows its new mesh now: its cells start to fly.</summary>
        public void Release(Vector3Int chunk)
        {
            if (Waiting == 0 || !heads.Remove(chunk, out int slot)) return;
            while (slot >= 0)
            {
                Shown?.Invoke(cells[slot]);
                slot = Free(slot);
            }
        }

        /// <summary>The chunk is no longer shown (streamed out): its cells break unseen.</summary>
        public void Drop(Vector3Int chunk)
        {
            if (Waiting == 0 || !heads.Remove(chunk, out int slot)) return;
            while (slot >= 0) slot = Free(slot);
        }

        private int Free(int slot)
        {
            int following = next[slot];
            next[slot] = free;
            free = slot;
            Waiting--;
            return following;
        }

        /// <summary>Forgets all waiting cells (a loaded world, <c>FlushAllNow</c>).</summary>
        public void Clear()
        {
            if (Waiting > 0) Reset();
        }

        /// <summary>Also forgets the notes and expected breaks of the old world.</summary>
        public void ClearAll()
        {
            Clear();
            noteCount = 0;
            expectedUntil = float.NegativeInfinity;
            for (int i = 0; i < MostExpected; i++) until[i] = float.NegativeInfinity;
        }

        // ------------------------------------------------------------------ co-op

        /// <summary>The host collects a note per break while guests are linked.</summary>
        public bool Noting
        {
            get => noting;
            set
            {
                noting = value;
                if (!value) noteCount = 0;
            }
        }

        private void Note(Vector3Int cell, in BreakSource source)
        {
            // Unknown sources need no note: a cell without one crumbles.
            if (source.Style == BreakStyle.Crumble) return;
            for (int i = noteCount - 1; i >= 0; i--)
            {
                ref var note = ref notes[i];
                if (note.style != (int)source.Style || (note.focus - source.Focus).sqrMagnitude > 1 ||
                    (note.axis - source.Axis).sqrMagnitude > .1f) continue;
                note.min = Vector3Int.Min(note.min, cell);
                note.max = Vector3Int.Max(note.max, cell);
                note.cells = Math.Max(note.cells, source.Cells);
                return;
            }
            if (noteCount >= MostNotes) return;
            notes[noteCount++] = new BreakNote
            {
                style = (int)source.Style, cells = source.Cells, focus = source.Focus, axis = source.Axis, radius = source.Radius,
                min = cell, max = cell
            };
        }

        /// <summary>Notes since the last call (null = none), for the update that carries the same cells.</summary>
        public BreakNote[] TakeNotes()
        {
            if (noteCount == 0) return null;
            var taken = new BreakNote[noteCount];
            Array.Copy(notes, taken, noteCount);
            noteCount = 0;
            return taken;
        }

        /// <summary>
        /// Cells of unknown source in this box break in the style of the note until <paramref name="end"/> (seconds of the
        /// clock of <see cref="Pick"/>): what the host wrote, or a collapse seen on this machine.
        /// </summary>
        public void Expect(in BreakNote note, float end)
        {
            if (!note.Valid) return;
            expected[nextExpected] = note;
            until[nextExpected] = end;
            nextExpected = (nextExpected + 1) % MostExpected;
            expectedUntil = Mathf.Max(expectedUntil, end);
        }

        private void Look(Vector3Int cell, float now, ref BreakSource chosen)
        {
            // Newest first.
            for (int i = 1; i <= MostExpected; i++)
            {
                int slot = (nextExpected - i + MostExpected) % MostExpected;
                if (now >= until[slot] || !expected[slot].Holds(cell)) continue;
                chosen = expected[slot].Source;
                return;
            }
        }

        /// <summary>True while a break of this style is expected round a place: a guest sees that a machine there digs.</summary>
        public bool Working(BreakStyle style, Vector3 place, float range, float now)
        {
            if (now >= expectedUntil) return false;
            for (int i = 0; i < MostExpected; i++)
                if (now < until[i] && expected[i].style == (int)style && (expected[i].focus - place).sqrMagnitude <= range * range) return true;
            return false;
        }

        /// <summary>
        /// Focus of the newest expected break of this style round a place (false = none): a guest tells one bite of a machine
        /// from the next by it.
        /// </summary>
        public bool Newest(BreakStyle style, Vector3 place, float range, float now, out Vector3 focus)
        {
            focus = default;
            if (now >= expectedUntil) return false;
            for (int i = 1; i <= MostExpected; i++)
            {
                int slot = (nextExpected - i + MostExpected) % MostExpected;
                if (now >= until[slot] || expected[slot].style != (int)style || (expected[slot].focus - place).sqrMagnitude > range * range) continue;
                focus = expected[slot].focus;
                return true;
            }
            return false;
        }
    }
}
