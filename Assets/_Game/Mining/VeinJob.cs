using System;
using System.Collections.Generic;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Nanite swarm (pure logic): eats its way through the connected cells of one material, starting at a seed cell,
    /// breadth first over the six face neighbours, at a fixed pace (<see cref="CellsPerSecond"/>) and up to
    /// <see cref="Limit"/> cells. Every removed cell is booked exactly once into <see cref="Target"/>; a full target ends
    /// the job as <see cref="ExcavationState.Full"/>. Protected cells stop the spread like other materials do.
    /// </summary>
    public sealed class VeinJob : IExcavation
    {
        /// <summary>Work units for one visited cell and one removal (same scale as <see cref="ExcavationJob"/>).</summary>
        private const int VisitCost = 1;
        /// <summary>Half size of the prefetch box around the seed (cells beyond it are sampled on demand).</summary>
        public const int PrefetchReach = 14;

        private static readonly Vector3Int[] Faces =
        {
            Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };

        public MaterialId Material { get; }
        public HarvestInventory Target { get; }
        public int Limit { get; }
        public float CellsPerSecond { get; }
        public ExcavationState State { get; private set; } = ExcavationState.Running;
        public int Mined { get; private set; }
        /// <summary>Last removed cell (where the swarm cloud is), or the seed before the first one.</summary>
        public Vector3Int Head { get; private set; }
        public Vector3Int Seed { get; }
        public event Action<VeinJob> Ended;

        private readonly Predicate<Vector3Int> protectedCell;
        private readonly Queue<Vector3Int> frontier = new Queue<Vector3Int>(256);
        private readonly HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
        private float allowance;

        public VeinJob(Vector3Int seed, MaterialId material, HarvestInventory target, int limit, float cellsPerSecond,
            Predicate<Vector3Int> protectedCell = null)
        {
            if (limit <= 0) throw new ArgumentOutOfRangeException(nameof(limit));
            if (!(cellsPerSecond > 0)) throw new ArgumentOutOfRangeException(nameof(cellsPerSecond));
            Target = target ?? throw new ArgumentNullException(nameof(target));
            Seed = Head = seed;
            Material = material;
            Limit = limit;
            CellsPerSecond = cellsPerSecond;
            this.protectedCell = protectedCell;
            frontier.Enqueue(seed);
            seen.Add(seed);
        }

        public bool Running => State == ExcavationState.Running;
        public Vector3Int Min => Seed - Vector3Int.one * PrefetchReach;
        public Vector3Int Max => Seed + Vector3Int.one * PrefetchReach;

        public void Tick(float seconds)
        {
            if (float.IsPositiveInfinity(seconds)) allowance = Limit;
            else if (seconds > 0) allowance = Mathf.Min(allowance + seconds * CellsPerSecond, Limit);
        }

        public void Cancel() => End(ExcavationState.Cancelled);

        public int Step(VoxelData terrain, int budget, List<Vector3Int> mined)
        {
            if (!Running) return 0;
            int spent = 0;
            while (spent < budget)
            {
                if (Mined >= Limit || frontier.Count == 0) { End(ExcavationState.Finished); break; }
                if (allowance < 1) break;
                var cell = frontier.Dequeue();
                spent += VisitCost;
                if (!terrain.IsSolid(cell) || terrain.MaterialAt(cell) != Material || (protectedCell != null && protectedCell(cell)))
                    continue;
                if (Target.Free < HarvestInventory.CubicMetre) { End(ExcavationState.Full); break; }
                if (!Target.TryMine(terrain, cell, HarvestInventory.CubicMetre, out _)) continue;
                mined.Add(cell);
                Mined++;
                Head = cell;
                allowance -= 1;
                spent += ExcavationJob.MineCost;
                foreach (var face in Faces)
                {
                    var next = cell + face;
                    if (seen.Add(next)) frontier.Enqueue(next);
                }
            }
            return spent;
        }

        private void End(ExcavationState state)
        {
            if (!Running) return;
            State = state;
            frontier.Clear();
            seen.Clear();
            Ended?.Invoke(this);
        }
    }
}
