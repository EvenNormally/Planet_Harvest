using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Which buildings need a new support check (plan §8, pure). Every standing building is tracked with the box of
    /// voxel chunks below its footprint (chunk keys, inclusive). A mined cell in one of these chunks marks the buildings
    /// over it once; <see cref="TryNext"/> hands them out one by one, so the scene checks at most a few per frame.
    /// Buffers are allocated once and reused (no allocation after warm-up).
    /// </summary>
    public sealed class SupportWatch
    {
        private struct Entry
        {
            public int Id;
            public Vector3Int Min, Max;
            public bool Pending;
        }

        /// <summary>Largest chunk box edge accepted per axis (guards against broken poses).</summary>
        public const int MaxChunkSpan = 8;

        private readonly List<Entry> entries = new List<Entry>(16);
        private readonly HashSet<Vector3Int> chunks = new HashSet<Vector3Int>();
        private readonly Queue<int> pending = new Queue<int>(16);

        /// <summary>Tracked buildings.</summary>
        public int Count => entries.Count;
        /// <summary>Buildings waiting for a check.</summary>
        public int PendingCount => pending.Count;
        /// <summary>Distinct chunks under all tracked buildings.</summary>
        public int ChunkCount => chunks.Count;

        /// <summary>Forgets every building and every pending check (before tracking the new layout).</summary>
        public void Clear()
        {
            entries.Clear();
            chunks.Clear();
            pending.Clear();
        }

        /// <summary>
        /// Tracks a building over the chunk box <paramref name="min"/>..<paramref name="max"/> (inclusive; the order of
        /// the corners does not matter). A box wider than <see cref="MaxChunkSpan"/> chunks per axis is clamped.
        /// </summary>
        public void Track(int id, Vector3Int min, Vector3Int max)
        {
            var low = Vector3Int.Min(min, max);
            var high = Vector3Int.Max(min, max);
            high = Vector3Int.Min(high, low + Vector3Int.one * (MaxChunkSpan - 1));
            entries.Add(new Entry { Id = id, Min = low, Max = high });
            for (int x = low.x; x <= high.x; x++)
            for (int y = low.y; y <= high.y; y++)
            for (int z = low.z; z <= high.z; z++)
                chunks.Add(new Vector3Int(x, y, z));
        }

        /// <summary>Whether any tracked building stands over this chunk.</summary>
        public bool Watches(Vector3Int chunk) => chunks.Contains(chunk);

        /// <summary>A cell of <paramref name="chunk"/> was mined: marks every building over it (once until checked). True if any.</summary>
        public bool Touch(Vector3Int chunk)
        {
            if (!chunks.Contains(chunk)) return false;
            bool any = false;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (chunk.x < entry.Min.x || chunk.y < entry.Min.y || chunk.z < entry.Min.z ||
                    chunk.x > entry.Max.x || chunk.y > entry.Max.y || chunk.z > entry.Max.z) continue;
                any = true;
                if (entry.Pending) continue;
                entry.Pending = true;
                entries[i] = entry;
                pending.Enqueue(entry.Id);
            }
            return any;
        }

        /// <summary>Marks every tracked building (after loading, joining or a layout change).</summary>
        public void MarkAll()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.Pending) continue;
                entry.Pending = true;
                entries[i] = entry;
                pending.Enqueue(entry.Id);
            }
        }

        /// <summary>The next building to check, in the order they were marked; false when none waits.</summary>
        public bool TryNext(out int id)
        {
            while (pending.Count > 0)
            {
                id = pending.Dequeue();
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].Id != id) continue;
                    var entry = entries[i];
                    if (!entry.Pending) break;
                    entry.Pending = false;
                    entries[i] = entry;
                    return true;
                }
            }
            id = 0;
            return false;
        }

        /// <summary>Grows a chunk box by one key (helper for the scene; start with <paramref name="empty"/> = true).</summary>
        public static void Encapsulate(ref Vector3Int min, ref Vector3Int max, ref bool empty, Vector3Int key)
        {
            if (empty)
            {
                min = max = key;
                empty = false;
                return;
            }
            min = Vector3Int.Min(min, key);
            max = Vector3Int.Max(max, key);
        }
    }
}
