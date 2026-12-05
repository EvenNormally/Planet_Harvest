using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Voxel
{
    /// <summary>
    /// Enumerates the cells of one island in portions: a breadth-first flood over the six faces through the solid cells
    /// of the live grid, seeded with the island's start and probe cells and never leaving its hull. Because an island is
    /// detached, the flood cannot reach anchored terrain; the hull and a visit cap are a safety net against stale data.
    /// Cells mined by others while the walk runs are simply not reached (or reported and then found to be air). Reuse one
    /// walker per drone: its buffers keep their capacity, so a walk only allocates while they grow to a new peak.
    /// </summary>
    public sealed class IslandCellWalker
    {
        private static readonly Vector3Int[] Faces =
        {
            Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };

        private readonly Queue<Vector3Int> queue = new Queue<Vector3Int>(256);
        private readonly HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
        private readonly List<Vector3Int> seeds = new List<Vector3Int>(IslandIndex.MaxProbesPerIsland + 1);
        private IIslandGrid grid;
        private Vector3Int min, max;
        private int limit;

        /// <summary>Island being walked (0 when idle).</summary>
        public int IslandId { get; private set; }
        /// <summary>Cells handed out so far.</summary>
        public int Visited { get; private set; }
        /// <summary>True once the flood has no cells left (or hit its visit cap).</summary>
        public bool Done { get; private set; } = true;
        /// <summary>True if the walk stopped at its visit cap (stale index data).</summary>
        public bool Overrun { get; private set; }
        /// <summary>Next cell the walk will hand out (valid while <see cref="Done"/> is false and a cell is queued).</summary>
        public bool TryPeek(out Vector3Int cell)
        {
            if (queue.Count > 0)
            {
                cell = queue.Peek();
                return true;
            }
            cell = default;
            return false;
        }

        /// <summary>
        /// Starts a walk over <paramref name="island"/>: seeds are its start cell and the probes the index keeps for it,
        /// as far as they are still solid and inside the hull.
        /// </summary>
        public void Begin(IIslandGrid source, IslandIndex index, in IslandInfo island)
        {
            Clear();
            grid = source;
            IslandId = island.Id;
            min = island.Min;
            max = island.Max;
            // Approximate islands may hold more cells than counted; the cap only guards against a leak.
            limit = island.Cells + island.Cells / 2 + 4096;
            seeds.Clear();
            seeds.Add(island.Start);
            index?.Probes(island.Id, seeds);
            for (int i = 0; i < seeds.Count; i++) Seed(seeds[i]);
            Done = queue.Count == 0;
        }

        /// <summary>Adds a seed cell (ignored if outside the hull, seen or not solid).</summary>
        public void Seed(Vector3Int cell)
        {
            if (grid == null || !Inside(cell) || seen.Contains(cell) || !grid.IsSolid(cell)) return;
            seen.Add(cell);
            queue.Enqueue(cell);
            Done = false;
        }

        /// <summary>Next cell of the island (solid when it was queued); false when the walk is done.</summary>
        public bool TryNext(out Vector3Int cell)
        {
            if (queue.Count == 0 || Visited >= limit)
            {
                Overrun = queue.Count > 0;
                Done = true;
                cell = default;
                return false;
            }
            cell = queue.Dequeue();
            Visited++;
            for (int i = 0; i < Faces.Length; i++)
            {
                var next = cell + Faces[i];
                if (!Inside(next) || seen.Contains(next) || !grid.IsSolid(next)) continue;
                seen.Add(next);
                queue.Enqueue(next);
            }
            return true;
        }

        /// <summary>Appends up to <paramref name="count"/> cells to <paramref name="into"/>; returns how many were added.</summary>
        public int Next(List<Vector3Int> into, int count)
        {
            int added = 0;
            while (added < count && TryNext(out var cell))
            {
                into.Add(cell);
                added++;
            }
            return added;
        }

        public void Clear()
        {
            queue.Clear();
            seen.Clear();
            Visited = 0;
            Overrun = false;
            Done = true;
            IslandId = 0;
        }

        private bool Inside(Vector3Int c) =>
            c.x >= min.x && c.y >= min.y && c.z >= min.z && c.x <= max.x && c.y <= max.y && c.z <= max.z;
    }
}
