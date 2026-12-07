using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// How a robot type divides a zone: shells of <see cref="Thickness"/> metres around the planet centre, each cut into
    /// square pieces of <see cref="PieceFields"/> fields, ploughed row by row with alternating direction. Shells are fixed
    /// to the planet, so neighbouring robots of one type leave a level floor.
    /// </summary>
    public readonly struct ZonePlan
    {
        public readonly int Thickness, PieceFields;

        public ZonePlan(int thickness, int pieceFields)
        {
            Thickness = Math.Max(1, thickness);
            PieceFields = Math.Max(1, pieceFields);
        }

        /// <summary>Pieces along one edge of a zone.</summary>
        public int Edge(in RobotZone zone) => Math.Max(1, zone.Side / PieceFields);

        /// <summary>Pieces of one shell of a zone.</summary>
        public int Pieces(in RobotZone zone) => Edge(in zone) * Edge(in zone);

        /// <summary>Shell whose cells reach from <c>index · thickness</c> up to the next one.</summary>
        public int ShellAt(double radius) => (int)Math.Floor(radius / Thickness);

        /// <summary>Lowest shell that still holds cells above a radius.</summary>
        public int ShellAbove(double radius) => (int)Math.Floor(radius / Thickness + 1e-6);

        /// <summary>Highest shell that holds cells below a radius.</summary>
        public int ShellBelow(double radius) => (int)Math.Ceiling(radius / Thickness - 1e-6) - 1;

        public float Bottom(int shell) => shell * Thickness;
        public float Top(int shell) => (shell + 1) * Thickness;

        /// <summary>Column and row (0 … edge − 1) of a piece; odd rows run backwards like a plough.</summary>
        public void Place(in RobotZone zone, int piece, out int column, out int row)
        {
            int edge = Edge(in zone);
            row = Mathf.Clamp(piece / edge, 0, edge - 1);
            column = piece - row * edge;
            if ((row & 1) != 0) column = edge - 1 - column;
        }

        /// <summary>The cells of one piece of a shell.</summary>
        public ZoneBlock Piece(ZoneGrid grid, in RobotZone zone, int shell, int piece)
        {
            Place(in zone, piece, out int column, out int row);
            int fields = zone.Side / Edge(in zone);
            return new ZoneBlock(grid, in zone, zone.U * zone.Side + column * fields, zone.V * zone.Side + row * fields, fields, fields,
                Bottom(shell), Top(shell));
        }

        /// <summary>Planet-local unit direction through the middle of a piece.</summary>
        public Vector3 Centre(ZoneGrid grid, in RobotZone zone, int piece)
        {
            Place(in zone, piece, out int column, out int row);
            float edge = Edge(in zone);
            return grid.Direction(in zone, (column + .5f) / edge, (row + .5f) / edge);
        }
    }

    /// <summary>
    /// One row of pieces of a robot zone (pure, run by <see cref="ExcavationScheduler"/>): each piece is counted, worked
    /// for its volume at the robot's rate and then removed at once; pieces without anything to cut are passed without
    /// waiting. Every removed cell is booked exactly once into <see cref="Target"/>; cells the gate refuses stay. A full
    /// hopper ends the job with the piece unfinished, so the next job continues there.
    /// </summary>
    public sealed class ZoneJob : IExcavation
    {
        private enum Phase { Count, Wait, Cut }

        /// <summary>Most working time carried from one piece into the next (s): no bursts after a long frame.</summary>
        public const float MaxCarry = .5f;

        private readonly ZoneGrid grid;
        private readonly RobotZone zone;
        private readonly ZonePlan plan;
        private readonly int shell, end;
        private readonly CellGate gate;
        private readonly float secondsPerCell;
        private ZoneBlock block;
        private Vector3Int cursor;
        private Phase phase;
        private int minable, refused;
        private float worked;

        public HarvestInventory Target { get; }
        public ExcavationState State { get; private set; } = ExcavationState.Running;
        public bool Running => State == ExcavationState.Running;
        public int Mined { get; private set; }
        /// <summary>Piece being worked; after the job the first piece that is not finished.</summary>
        public int Piece { get; private set; }
        /// <summary>The piece holds something to cut and is being worked (animation).</summary>
        public bool Cutting => Running && phase != Phase.Count;
        /// <summary>Pieces that lost at least one cell.</summary>
        public int Strokes { get; private set; }
        /// <summary>Solid cells of finished pieces left standing as too hard, and their hardest class.</summary>
        public int Refused { get; private set; }
        public int HardestRefused { get; private set; }
        /// <summary>Some cell of the finished pieces was air before the robot came: there can be softer rock below it.</summary>
        public bool Open { get; private set; }
        public Vector3Int Min { get; }
        public Vector3Int Max { get; }
        /// <summary>Called once when the job leaves the running state (finished, full or cancelled).</summary>
        public event Action<ZoneJob> Ended;

        /// <param name="piece">First piece of the job; it works up to the end of that row.</param>
        /// <param name="worked">Working time already spent (carry of the last job, s).</param>
        public ZoneJob(ZoneGrid grid, in RobotZone zone, in ZonePlan plan, int shell, int piece, HarvestInventory target, in CellGate gate,
            float secondsPerCell, float worked = 0)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            Target = target ?? throw new ArgumentNullException(nameof(target));
            this.zone = zone;
            this.plan = plan;
            this.shell = shell;
            this.gate = gate;
            this.secondsPerCell = Mathf.Max(0, secondsPerCell);
            this.worked = Mathf.Clamp(worked, 0, MaxCarry);
            int edge = plan.Edge(in zone);
            Piece = piece;
            end = (piece / edge + 1) * edge;
            Vector3Int min = Vector3Int.one * int.MaxValue, max = Vector3Int.one * int.MinValue;
            for (int i = piece; i < end; i++)
            {
                var part = plan.Piece(grid, in zone, shell, i);
                min = Vector3Int.Min(min, part.Min);
                max = Vector3Int.Max(max, part.Max);
            }
            Min = min;
            Max = max;
            Enter();
        }

        /// <summary>Working time left over for the next job (s).</summary>
        public float Carry => Mathf.Clamp(worked, 0, MaxCarry);

        private void Enter()
        {
            if (Piece >= end) return;
            block = plan.Piece(grid, in zone, shell, Piece);
            phase = Phase.Count;
            minable = refused = 0;
            cursor = block.Min;
        }

        /// <summary>
        /// Working time passes. A forced run (save, finale: infinity) ends the job where it stands instead of clearing a
        /// whole row in one frame; the robot starts again with the same piece.
        /// </summary>
        public void Tick(float seconds)
        {
            if (!Running || !(seconds > 0)) return;
            if (float.IsPositiveInfinity(seconds)) { End(ExcavationState.Cancelled); return; }
            worked += seconds;
        }

        public void Cancel() => End(ExcavationState.Cancelled);

        public int Step(VoxelData terrain, int budget, List<Vector3Int> mined)
        {
            int spent = 0;
            while (Running && spent < budget)
            {
                if (Piece >= end) { End(ExcavationState.Finished); break; }
                if (phase == Phase.Wait)
                {
                    float needed = minable * secondsPerCell;
                    if (worked < needed) break;
                    worked = Mathf.Min(worked - needed, MaxCarry);
                    phase = Phase.Cut;
                    cursor = block.Min;
                }
                if (cursor.x > block.Max.x)
                {
                    if (phase == Phase.Count && minable > 0)
                    {
                        phase = Phase.Wait;
                        continue;
                    }
                    if (phase == Phase.Cut) Strokes++;
                    Refused += refused;
                    Piece++;
                    Enter();
                    continue;
                }
                var cell = cursor;
                Advance();
                spent++;
                if (!block.Contains(cell.x, cell.y, cell.z)) continue;
                var access = gate.Check(terrain, cell, gate.Restricts, out var stratum);
                if (phase == Phase.Count)
                {
                    if (access == Access.Allowed) minable++;
                    else if (access == Access.Air) Open = true;
                    else if (access == Access.TooHard)
                    {
                        refused++;
                        HardestRefused = Math.Max(HardestRefused, StrataMap.Hardness(stratum));
                    }
                    continue;
                }
                if (access != Access.Allowed) continue;
                if (Target.Free < HarvestInventory.CubicMetre) { End(ExcavationState.Full); break; }
                if (!Target.TryMine(terrain, cell, HarvestInventory.CubicMetre, out _)) continue;
                mined.Add(cell);
                Mined++;
                spent += ExcavationJob.MineCost;
            }
            return spent;
        }

        private void Advance()
        {
            if (++cursor.z <= block.Max.z) return;
            cursor.z = block.Min.z;
            if (++cursor.y <= block.Max.y) return;
            cursor.y = block.Min.y;
            cursor.x++;
        }

        private void End(ExcavationState state)
        {
            if (!Running) return;
            State = state;
            Ended?.Invoke(this);
        }
    }
}
