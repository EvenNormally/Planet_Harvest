using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Drones
{
    /// <summary>
    /// A drone's cut through one island (pure logic, an <see cref="IExcavation"/> for the
    /// <see cref="ExcavationScheduler"/>, modelled on <see cref="VeinJob"/>): takes the island's cells in portions from an
    /// <see cref="IslandCellWalker"/>, asks <see cref="CellGate"/> for every cell (air, heart, protection, hardness of the
    /// hangar level) and skips material outside the freight program. Every removed cell is booked exactly once into the
    /// drone buffer through <see cref="HarvestInventory"/>; a cell that is air by now (someone else mined it) books nothing.
    /// A full buffer pauses the job (it keeps its place in the queue and spends no work); a forced run
    /// (<see cref="Tick"/> with infinity: save, <see cref="ExcavationScheduler.CompleteAll"/>) cancels it instead, so the
    /// scheduler never waits on it and a save never finishes a whole island in one frame.
    /// </summary>
    public sealed class DroneCutJob : IExcavation
    {
        private const int VisitCost = 1;

        private readonly IslandCellWalker walker;
        private readonly HarvestInventory buffer;
        private readonly CellGate gate;
        private readonly FreightProgram program;
        private float allowance;
        private bool hasPending;
        private Vector3Int pending;
        private MaterialId pendingMaterial;

        public int IslandId { get; }
        public float CellsPerSecond { get; }
        public ExcavationState State { get; private set; } = ExcavationState.Running;
        public bool Running => State == ExcavationState.Running;
        /// <summary>Cells this job removed (each booked once into the buffer).</summary>
        public int Mined { get; private set; }
        /// <summary>Island cells left standing because their layer is too hard for the hangar level.</summary>
        public int Refused { get; private set; }
        /// <summary>Highest hardness class among the refused cells (0 if none).</summary>
        public int HardestRefused { get; private set; }
        /// <summary>Island cells left standing because their material is outside the freight program.</summary>
        public int Foreign { get; private set; }
        /// <summary>Island cells left standing because they are heart or protected.</summary>
        public int Blocked { get; private set; }
        /// <summary>Cells found to be air when their turn came (mined by someone else).</summary>
        public int Vanished { get; private set; }
        /// <summary>Last removed cell.</summary>
        public Vector3Int Head { get; private set; }
        public Vector3Int Min { get; }
        public Vector3Int Max { get; }

        /// <summary>True while the next cell waits for room in the buffer.</summary>
        public bool Paused => Running && hasPending && buffer.FreeFor(pendingMaterial) < HarvestInventory.CubicMetre;

        /// <param name="walker">The drone's walker (reused); <see cref="IslandCellWalker.Begin"/> is called here.</param>
        /// <param name="program">Freight program; null cuts every resource.</param>
        public DroneCutJob(IslandCellWalker walker, IslandIndex index, IIslandGrid grid, in IslandInfo island,
            HarvestInventory buffer, in CellGate gate, FreightProgram program, float cellsPerSecond)
        {
            if (!(cellsPerSecond > 0)) throw new ArgumentOutOfRangeException(nameof(cellsPerSecond));
            this.walker = walker ?? throw new ArgumentNullException(nameof(walker));
            this.buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            this.gate = gate;
            this.program = program;
            IslandId = island.Id;
            CellsPerSecond = cellsPerSecond;
            Min = island.Min;
            Max = island.Max;
            Head = island.Start;
            walker.Begin(grid, index, island);
        }

        /// <summary>Next cell the job will look at (for saves: a cell of the island that was solid when queued).</summary>
        public bool TryPeekNext(out Vector3Int cell)
        {
            if (hasPending)
            {
                cell = pending;
                return true;
            }
            return walker.TryPeek(out cell);
        }

        public void Tick(float seconds)
        {
            if (float.IsPositiveInfinity(seconds))
            {
                // Forced runs (save, CompleteAll, RunNow) never finish a drone cut in one frame: the cut ends here (every
                // removed cell is booked already) and the drone starts a new one on the same island.
                End(ExcavationState.Cancelled);
                return;
            }
            if (!(seconds > 0)) return;
            // At most one second of pace is kept, so a long pause does not end in a burst.
            allowance = Mathf.Min(allowance + seconds * CellsPerSecond, Mathf.Max(1f, CellsPerSecond));
        }

        public void Cancel() => End(ExcavationState.Cancelled);

        public int Step(VoxelData terrain, int budget, List<Vector3Int> mined)
        {
            if (!Running || terrain == null) return 0;
            int spent = 0;
            while (spent < budget)
            {
                if (allowance < 1) break;
                Vector3Int cell;
                if (hasPending)
                {
                    // Waiting for room: no work is spent, so the scheduler moves on to other jobs.
                    if (buffer.FreeFor(pendingMaterial) < HarvestInventory.CubicMetre) break;
                    cell = pending;
                    hasPending = false;
                }
                else
                {
                    if (!walker.TryNext(out cell))
                    {
                        End(ExcavationState.Finished);
                        break;
                    }
                    spent += VisitCost;
                }
                var access = gate.Check(terrain, cell, gate.Restricts, out var stratum);
                if (access == Access.Air)
                {
                    Vanished++;
                    continue;
                }
                if (access == Access.TooHard)
                {
                    Refused++;
                    HardestRefused = Math.Max(HardestRefused, StrataMap.Hardness(stratum));
                    continue;
                }
                if (access != Access.Allowed)
                {
                    Blocked++;
                    continue;
                }
                var material = terrain.MaterialAt(cell);
                if (program != null && !program.Contains(material))
                {
                    Foreign++;
                    continue;
                }
                if (buffer.FreeFor(material) < HarvestInventory.CubicMetre)
                {
                    pending = cell;
                    pendingMaterial = material;
                    hasPending = true;
                    break;
                }
                if (!buffer.TryMine(terrain, cell, HarvestInventory.CubicMetre, out _)) continue;
                mined.Add(cell);
                Mined++;
                Head = cell;
                allowance -= 1;
                spent += ExcavationJob.MineCost;
            }
            return spent;
        }

        private void End(ExcavationState state)
        {
            if (!Running) return;
            State = state;
        }
    }
}
