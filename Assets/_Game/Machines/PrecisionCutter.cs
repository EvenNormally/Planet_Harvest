using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Cutter of the precision robot (pure logic, no Unity objects): a stroke at contact i removes the cells of contact
    /// i's patch (<see cref="RobotWorkArea.PatchBegin"/>) one by one through <see cref="CellGate"/> — air, heart, the
    /// robot's protection predicate (area, foundations, material filter) and the layer hardness — and books every removed
    /// cell once into the hopper. Unlike a shaped stroke it does not need the contact cell itself, so air pockets and
    /// filtered cells never hide neighbouring cells, and clearing every patch clears the whole area.
    /// At most <see cref="DrillRobot.StrokeRemaining"/> cells per call; refusals are counted once per complete patch scan.
    /// </summary>
    public sealed class PrecisionCutter
    {
        private readonly DrillRobot robot;
        private RobotWorkArea countedArea;
        private int countedContact = -1;

        /// <summary>Terrain the robot digs (scene: the planet's voxel data).</summary>
        public VoxelData Terrain { get; set; }
        /// <summary>Layers of the planet; null cuts every layer (tests, planets without strata).</summary>
        public StrataMap Strata { get; set; }
        /// <summary>Highest hardness class cut (depot stage and contract floors, see <see cref="RobotSpec.HardnessAt"/>).</summary>
        public int Hardness { get; set; } = DrillRobot.Hardness;
        /// <summary>Called for every removed cell (scene: mark the planet chunk dirty). Optional.</summary>
        public Action<Vector3Int> Removed { get; set; }
        /// <summary>The cut as the robot's delegate (allocated once).</summary>
        public DrillRobot.Cutter Cutter { get; }

        public PrecisionCutter(DrillRobot robot, VoxelData terrain, StrataMap strata = null)
        {
            this.robot = robot ?? throw new ArgumentNullException(nameof(robot));
            Terrain = terrain;
            Strata = strata;
            Cutter = Cut;
        }

        public int Cut(Vector3Int contact, Vector3 axis, HarvestInventory hopper, Predicate<Vector3Int> blocked)
        {
            var area = robot.Area;
            int index = robot.Cursor;
            if (Terrain == null || hopper == null || area == null || (uint)index >= (uint)area.Contacts.Count ||
                area.Contacts[index] != contact)
                return 0;
            int limit = robot.StrokeRemaining;
            if (limit <= 0) return 0;
            if (!ReferenceEquals(area, countedArea))
            {
                countedArea = area;
                countedContact = -1;
            }
            var gate = new CellGate(Strata, new Clearance(Hardness), blocked);
            bool testStrata = gate.Restricts;
            int end = area.PatchEnd(index);
            int cut = 0, refused = 0, hardest = 0;
            bool complete = true;
            for (int k = area.PatchBegin(index); k < end; k++)
            {
                if (cut >= limit || hopper.Free < HarvestInventory.CubicMetre)
                {
                    complete = false;
                    break;
                }
                var cell = area.PatchCell(k);
                var access = gate.Check(Terrain, cell, testStrata, out var stratum);
                if (access == Access.TooHard)
                {
                    refused++;
                    hardest = Math.Max(hardest, StrataMap.Hardness(stratum));
                    continue;
                }
                if (access != Access.Allowed) continue;
                // A cell without room in the hopper stays; the patch is scanned again after unloading.
                if (!hopper.TryMine(Terrain, cell, HarvestInventory.CubicMetre, out _))
                {
                    complete = false;
                    continue;
                }
                Removed?.Invoke(cell);
                cut++;
            }
            // A patch rescanned after an interrupted scan (quota, full hopper) must not count its hard cells twice.
            if (complete && countedContact != index)
            {
                countedContact = index;
                robot.NoteRefused(refused, hardest);
            }
            return cut;
        }
    }
}
