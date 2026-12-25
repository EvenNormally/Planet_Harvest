using System;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// What was seen of many things in the last frame, found again by key (pure; allocates only when it has to grow). A pass:
    /// <see cref="Begin"/>, <see cref="See"/> for everything that is there, then <see cref="TakeGone"/> until it returns
    /// false. So a sound knows what is new, what changed and what disappeared without an event in the game.
    /// </summary>
    public sealed class SeenList<T> where T : struct
    {
        private int[] keys;
        private T[] items;
        private bool[] seen;
        private int gone;

        /// <param name="size">Things it holds before it grows.</param>
        public SeenList(int size)
        {
            keys = new int[size];
            items = new T[size];
            seen = new bool[size];
        }

        public int Count { get; private set; }

        public void Begin()
        {
            for (int i = 0; i < Count; i++) seen[i] = false;
            gone = 0;
        }

        /// <summary>
        /// The memory of a thing, to read and to write; <paramref name="fresh"/> (and default) when it was not there before.
        /// <paramref name="hint"/> is its number in this pass: things mostly keep their order, so it is looked up there first.
        /// The reference is good until the next call.
        /// </summary>
        public ref T See(int key, int hint, out bool fresh)
        {
            fresh = false;
            int at = (uint)hint < (uint)Count && keys[hint] == key ? hint : IndexOf(key);
            if (at < 0)
            {
                fresh = true;
                at = Count;
                if (at == keys.Length)
                {
                    int size = Math.Max(8, at * 2);
                    Array.Resize(ref keys, size);
                    Array.Resize(ref items, size);
                    Array.Resize(ref seen, size);
                }
                keys[at] = key;
                items[at] = default;
                Count++;
            }
            seen[at] = true;
            return ref items[at];
        }

        /// <summary>After everything was seen: takes out the next thing that is no longer there. False when none is left.</summary>
        public bool TakeGone(out int key, out T last)
        {
            while (gone < Count && seen[gone]) gone++;
            if (gone >= Count)
            {
                key = 0;
                last = default;
                return false;
            }
            key = keys[gone];
            last = items[gone];
            // The others keep their order.
            Count--;
            Array.Copy(keys, gone + 1, keys, gone, Count - gone);
            Array.Copy(items, gone + 1, items, gone, Count - gone);
            Array.Copy(seen, gone + 1, seen, gone, Count - gone);
            return true;
        }

        /// <summary>Forgets everything (another world was loaded).</summary>
        public void Clear()
        {
            Count = 0;
            gone = 0;
        }

        private int IndexOf(int key)
        {
            for (int i = 0; i < Count; i++) if (keys[i] == key) return i;
            return -1;
        }
    }
}
