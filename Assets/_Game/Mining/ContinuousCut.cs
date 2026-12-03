using System;
using System.Collections.Generic;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>Why a continuous tool does or does not cut right now (HUD text and tests).</summary>
    public enum ContinuousState : byte
    {
        /// <summary>Never started.</summary>
        Idle,
        /// <summary>Removed material in the last step or is filling its budget at a target it may cut.</summary>
        Cutting,
        /// <summary>The button was let go; the budget is gone.</summary>
        Released,
        /// <summary>Nothing solid in reach.</summary>
        NoTarget,
        /// <summary>Everything in front is too hard (or protected) for this stage.</summary>
        Locked,
        /// <summary>The backpack has no room for another cubic metre.</summary>
        PackFull
    }

    /// <summary>
    /// Continuous cut of the suction trunk and the twin rotor (Plan 3.3), pure logic: while held, the tool earns a budget
    /// of <c>rate × dt</c> cubic metres (capped at <see cref="BudgetSeconds"/> of work, so a frame spike cannot burst) and
    /// spends it on the cells nearest the aimed cell inside the cone from the eye. The removed volume over time does not
    /// depend on the frame rate. Letting go drops the budget. Every removed cell is booked once into the pack through
    /// <see cref="HarvestInventory.TryMine"/>; cells the gate refuses stay standing. No allocation per step.
    /// </summary>
    public sealed class ContinuousCut
    {
        /// <summary>Most work the budget may hold (seconds of the rate).</summary>
        public const float BudgetSeconds = .25f;
        /// <summary>Largest front radius in cells the neighbourhood table covers.</summary>
        public const float MaxRadius = 2.5f;
        /// <summary>Cells one step may remove at most (frame spikes).</summary>
        public const int MaxCellsPerStep = 64;

        /// <summary>Neighbour offsets within <see cref="MaxRadius"/>, nearest first (shared, built once).</summary>
        private static readonly Vector3Int[] Offsets = BuildOffsets();

        private static Vector3Int[] BuildOffsets()
        {
            int r = Mathf.CeilToInt(MaxRadius);
            float limit = MaxRadius * MaxRadius;
            var list = new List<Vector3Int>();
            for (int x = -r; x <= r; x++)
            for (int y = -r; y <= r; y++)
            for (int z = -r; z <= r; z++)
                if (x * x + y * y + z * z <= limit) list.Add(new Vector3Int(x, y, z));
            list.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
            return list.ToArray();
        }

        public ContinuousState State { get; private set; } = ContinuousState.Idle;
        /// <summary>Cubic metres the tool may still remove (fractional).</summary>
        public float Budget { get; private set; }
        /// <summary>Cells removed since the last <see cref="Release"/>.</summary>
        public int Removed { get; private set; }
        /// <summary>Highest hardness class refused in the last step (0 if none).</summary>
        public int HardestRefused { get; private set; }

        /// <summary>
        /// One frame of holding. <paramref name="eye"/> and <paramref name="axis"/> are the view ray in cell space,
        /// <paramref name="contact"/> the aimed solid cell (<paramref name="hasContact"/> false: nothing in reach).
        /// <paramref name="rate"/> m³/s, <paramref name="radius"/> the front radius in cells (≤ <see cref="MaxRadius"/>),
        /// <paramref name="cone"/> the full opening angle in degrees. <paramref name="only"/> (not None) restricts the cut to
        /// one material (sorting flap); <paramref name="floorRadius"/> &gt; 0 keeps cells whose centre is closer to the
        /// planet centre than that (side guide). Removed cells are appended to <paramref name="removed"/>; the planet's
        /// chunks are marked when <paramref name="moon"/> is set.
        /// </summary>
        public ContinuousState Step(VoxelPlanet moon, VoxelData terrain, HarvestInventory pack, in CellGate gate, Vector3 eye,
            Vector3 axis, Vector3Int contact, bool hasContact, float rate, float radius, float cone, float dt, MaterialId only,
            float floorRadius, List<Vector3Int> removed)
        {
            HardestRefused = 0;
            // Room for ore counts (ore compartment); bulk cells without room are skipped below and stay standing.
            if (pack.FreeForOre < HarvestInventory.CubicMetre)
            {
                Budget = 0;
                return State = ContinuousState.PackFull;
            }
            if (!hasContact || terrain == null || !(rate > 0))
            {
                Budget = 0;
                return State = ContinuousState.NoTarget;
            }
            if (dt > 0 && !float.IsInfinity(dt)) Budget = Mathf.Min(Budget + rate * dt, rate * BudgetSeconds + 1);
            radius = Mathf.Clamp(radius, .5f, MaxRadius);
            float radiusSq = radius * radius;
            float cosHalf = Mathf.Cos(Mathf.Clamp(cone, 1, 179) * .5f * Mathf.Deg2Rad);
            if (axis.sqrMagnitude > 1e-6f) axis.Normalize();
            float floorSq = floorRadius > 0 ? floorRadius * floorRadius : 0;

            bool testStrata = gate.Restricts;
            if (testStrata)
            {
                int extent = Mathf.CeilToInt(radius);
                gate.Survey(contact - Vector3Int.one * extent, contact + Vector3Int.one * extent, out bool allPass, out _);
                testStrata = !allPass;
            }

            int taken = 0, candidates = 0, noRoom = 0;
            bool scanned = Budget >= 1;
            for (int i = 0; scanned && i < Offsets.Length; i++)
            {
                var offset = Offsets[i];
                if (offset.sqrMagnitude > radiusSq) break;
                if (Budget < 1 || taken >= MaxCellsPerStep) break;
                var cell = contact + offset;
                if (i > 0)
                {
                    // Cone from the eye; the aimed cell itself always counts.
                    Vector3 toCell = (Vector3)cell + new Vector3(.5f, .5f, .5f) - eye;
                    float distance = toCell.magnitude;
                    if (distance > 1e-4f && Vector3.Dot(toCell, axis) < cosHalf * distance) continue;
                }
                if (floorSq > 0 && ((Vector3)cell + new Vector3(.5f, .5f, .5f)).sqrMagnitude < floorSq) continue;
                var material = terrain.MaterialAt(cell);
                if (material == MaterialId.None) continue;
                if (only != MaterialId.None && material != only) continue;
                var access = gate.Check(terrain, cell, testStrata, out var stratum);
                if (access == Access.Air) continue;
                candidates++;
                if (access == Access.TooHard)
                {
                    HardestRefused = Math.Max(HardestRefused, StrataMap.Hardness(stratum));
                    continue;
                }
                if (access != Access.Allowed) continue;
                if (pack.FreeFor(material) < HarvestInventory.CubicMetre)
                {
                    // Bulk with a full bulk part (ore compartment still free): the cell stays standing.
                    noRoom++;
                    continue;
                }
                if (!pack.TryMine(terrain, cell, HarvestInventory.CubicMetre, out _)) continue;
                if ((object)moon != null) moon.Changed(cell, true);
                removed.Add(cell);
                Budget -= 1;
                taken++;
                Removed++;
                if (pack.FreeForOre < HarvestInventory.CubicMetre)
                {
                    Budget = 0;
                    return State = ContinuousState.PackFull;
                }
            }
            if (taken > 0) return State = ContinuousState.Cutting;
            if (scanned && noRoom > 0)
            {
                // Only cells the pack has no room for: as full as before the ore compartment existed for this material.
                Budget = 0;
                return State = ContinuousState.PackFull;
            }
            if (!scanned)
            {
                // Budget below one cell this frame: keep the last verdict (no flicker between frames).
                return State = State == ContinuousState.Locked || State == ContinuousState.NoTarget
                    ? State : ContinuousState.Cutting;
            }
            // Nothing removable in front: at most one cell of budget waits, so nothing piles up for a burst later.
            Budget = Mathf.Min(Budget, 1);
            return State = candidates == 0 ? ContinuousState.NoTarget : ContinuousState.Locked;
        }

        /// <summary>Button let go: the budget is dropped, nothing carries over to the next hold.</summary>
        public void Release()
        {
            Budget = 0;
            Removed = 0;
            HardestRefused = 0;
            if (State != ContinuousState.Idle) State = ContinuousState.Released;
        }
    }
}
