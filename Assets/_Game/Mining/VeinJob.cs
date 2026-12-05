using System;
using System.Collections.Generic;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Nanite swarm (pure logic): eats its way through the connected cells of one material, starting at a seed cell,
    /// breadth first over the six face neighbours, at a fixed pace (<see cref="CellsPerSecond"/>) and up to
    /// <see cref="Limit"/> cells. Every removed cell is booked exactly once into <see cref="Target"/>; a full target ends
    /// the job as <see cref="ExcavationState.Full"/>. Protected cells stop the spread like other materials do. With the
    /// vein bridge (<see cref="Bridges"/>, nanite swarm stage 2) the swarm also jumps straight over exactly one solid cell
    /// of another material to a cell of its own material right behind it; the skipped cell stays standing.
    /// </summary>
    public sealed class VeinJob : IExcavation
    {
        /// <summary>
        /// Vein bridge rule (pure): from a vein cell the swarm may jump over <paramref name="gap"/> to
        /// <paramref name="behind"/> when the gap is a solid cell of another material that the gate would allow or only
        /// refuse for hardness (never heart, never protected, never air) and the cell behind it is of the vein's
        /// material. A gap of two cells is never bridged: the cell behind the first one is the second gap cell.
        /// </summary>
        public static bool CanBridge(MaterialId vein, MaterialId gap, Access gapAccess, MaterialId behind) =>
            vein != MaterialId.None && behind == vein && gap != MaterialId.None && gap != vein && gap != MaterialId.PlanetHeart &&
            (gapAccess == Access.Allowed || gapAccess == Access.TooHard);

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
        /// <summary>Vein cells left standing because their layer is too hard for the gate (the spread stops there).</summary>
        public int Refused { get; private set; }
        /// <summary>Highest hardness class among the refused cells (0 if none was refused).</summary>
        public int HardestRefused { get; private set; }
        /// <summary>Vein bridge (nanite swarm stage 2): jumps over one cell of another material.</summary>
        public bool Bridges { get; }

        private readonly CellGate gate;
        private readonly Queue<Vector3Int> frontier = new Queue<Vector3Int>(256);
        private readonly HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
        private float allowance;

        public VeinJob(Vector3Int seed, MaterialId material, HarvestInventory target, int limit, float cellsPerSecond,
            Predicate<Vector3Int> protectedCell = null)
            : this(seed, material, target, limit, cellsPerSecond, CellGate.Unrestricted(protectedCell)) { }

        /// <summary>
        /// Swarm whose cells pass <paramref name="gate"/>: a vein cell that is too hard, heart or protected is left
        /// standing and the swarm does not spread through it. The spread has no fixed box, so every vein cell is tested.
        /// <paramref name="bridge"/> turns on the vein bridge (<see cref="CanBridge"/>).
        /// </summary>
        public VeinJob(Vector3Int seed, MaterialId material, HarvestInventory target, int limit, float cellsPerSecond,
            in CellGate gate, bool bridge = false)
        {
            if (limit <= 0) throw new ArgumentOutOfRangeException(nameof(limit));
            if (!(cellsPerSecond > 0)) throw new ArgumentOutOfRangeException(nameof(cellsPerSecond));
            Target = target ?? throw new ArgumentNullException(nameof(target));
            Seed = Head = seed;
            Material = material;
            Limit = limit;
            CellsPerSecond = cellsPerSecond;
            Bridges = bridge;
            this.gate = gate;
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
                // Other materials, air and removed cells (material None) end the spread here.
                if (terrain.MaterialAt(cell) != Material) continue;
                var access = gate.Check(terrain, cell, gate.Restricts, out var stratum);
                if (access == Access.TooHard)
                {
                    Refused++;
                    HardestRefused = Math.Max(HardestRefused, StrataMap.Hardness(stratum));
                    continue;
                }
                if (access != Access.Allowed) continue;
                // One material only: its own room (ore may use the ore compartment).
                if (Target.FreeFor(Material) < HarvestInventory.CubicMetre) { End(ExcavationState.Full); break; }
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
                    if (!Bridges) continue;
                    // Vein bridge: straight over one foreign cell (it stays) to the vein material right behind it.
                    var behind = next + face;
                    if (seen.Contains(behind)) continue;
                    var gap = terrain.MaterialAt(next);
                    if (gap == Material || gap == MaterialId.None) continue;
                    if (!CanBridge(Material, gap, gate.Check(terrain, next), terrain.MaterialAt(behind))) continue;
                    seen.Add(behind);
                    frontier.Enqueue(behind);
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
