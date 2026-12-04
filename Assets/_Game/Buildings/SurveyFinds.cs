using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>One deposit the survey station reports.</summary>
    public readonly struct SurveyFind
    {
        public readonly MaterialId Material;
        /// <summary>Planet-local cell (its centre is cell + 0.5).</summary>
        public readonly Vector3Int Cell;
        /// <summary>Connected cells of the material (1 m³ each), counted up to <see cref="ResidueSearch.RestCap"/> ("500+").</summary>
        public readonly int RestCells;
        /// <summary>Distance from the asking point to the cell centre (metres).</summary>
        public readonly float Distance;
        /// <summary>Planet-local unit direction from the asking point to the cell centre (the scene turns it into a bearing).</summary>
        public readonly Vector3 Direction;

        public SurveyFind(MaterialId material, Vector3Int cell, int restCells, Vector3 from)
        {
            Material = material;
            Cell = cell;
            RestCells = restCells;
            Vector3 offset = new Vector3(cell.x + .5f, cell.y + .5f, cell.z + .5f) - from;
            Distance = offset.magnitude;
            Direction = Distance > 1e-6f ? offset / Distance : Vector3.zero;
        }

        public bool Found => Material != MaterialId.None;
        public bool RestCapped => RestCells >= ResidueSearch.RestCap;
    }

    /// <summary>
    /// Find list of a survey station (plan §4): kept up to date in the background in time slices by reusing
    /// <see cref="ResidueSearch"/> (one material filter after the other over the program's ores), so E answers at once
    /// with the nearest deposit (material, remaining amount, direction). Finds that were mined away meanwhile are skipped
    /// at answer time. Level 1 keeps one find per material within <see cref="LevelOneRadius"/>; level 2 three per
    /// material within <see cref="LevelTwoRadius"/> and marks the three nearest. Buffers are allocated once.
    /// </summary>
    public sealed class SurveyFinds
    {
        /// <summary>Search radius in cells (Chebyshev) per level.</summary>
        public const int LevelOneRadius = 40, LevelTwoRadius = 64;
        /// <summary>Marks of level 2.</summary>
        public const int MaxMarks = ResidueSearch.MaxMarkers;
        /// <summary>Instant fallback when the list is still empty: sampled ore bearing within this range (metres).</summary>
        public const float FallbackRange = 32;
        /// <summary>Suggested cells per frame for <see cref="Step"/>.</summary>
        public const int FrameBudget = 4000;
        /// <summary>
        /// Cells per frame once the list has been filled once: the finds only go stale by mining, and an answer checks
        /// each find against the terrain anyway, so the refresh may be slow (the full budget cost 0.7 ms per frame, QA-010).
        /// </summary>
        public const int RefreshBudget = 400;

        private const int Slots = HarvestInventory.MaterialSlots;
        private readonly ResidueSearch search = new ResidueSearch();
        private readonly MaterialId[] targets = new MaterialId[Slots];
        private readonly Vector3Int[] cells = new Vector3Int[Slots * MaxMarks];
        private readonly int[] rests = new int[Slots * MaxMarks];
        private readonly int[] counts = new int[Slots];
        private int targetCount, cursor, radius, markers;
        private Vector3Int origin;

        /// <summary>Changes whenever the list changes (display).</summary>
        public int Revision { get; private set; }
        /// <summary>Completed passes over every target material.</summary>
        public int Cycles { get; private set; }
        public int TargetCount => targetCount;
        public MaterialId Target(int index) => targets[index];
        public Vector3Int Origin => origin;
        public int Radius => radius;

        /// <summary>Number of stored finds (all materials).</summary>
        public int Count
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < targetCount; i++) sum += counts[i];
                return sum;
            }
        }

        /// <summary>
        /// (Re)starts the list around a station cell for a level (0 = level 1). Targets are the ores of the program
        /// (<see cref="OreBearing.IsOre"/>), or every terrain material of it if it has no ore. Clears every find.
        /// </summary>
        public void Configure(Vector3Int stationCell, FreightProgram program, int level)
        {
            search.Cancel();
            origin = stationCell;
            radius = level >= 1 ? LevelTwoRadius : LevelOneRadius;
            markers = level >= 1 ? MaxMarks : 1;
            targetCount = 0;
            if (program != null)
            {
                foreach (var spec in program.Materials)
                    if (OreBearing.IsOre(spec.Id)) targets[targetCount++] = spec.Id;
                if (targetCount == 0)
                    foreach (var spec in program.Materials)
                        if (spec.Id.IsTerrain()) targets[targetCount++] = spec.Id;
            }
            Array.Clear(counts, 0, counts.Length);
            cursor = 0;
            Cycles = 0;
            Revision++;
        }

        /// <summary>
        /// One background slice: visits at most <paramref name="budget"/> cells of the current material's search and
        /// stores its finds when it completes. Returns true while there is work (always, once configured: the list cycles).
        /// </summary>
        public bool Step<TSource>(TSource source, int budget) where TSource : IOreSource
        {
            if (targetCount == 0 || budget <= 0) return false;
            if (!search.Running) search.Begin(origin, radius, targets[cursor], markers, true);
            search.Step(source, budget);
            if (search.Running) return true;
            int slot = cursor;
            counts[slot] = Math.Min(search.Count, MaxMarks);
            for (int i = 0; i < counts[slot]; i++)
            {
                cells[slot * MaxMarks + i] = search.Cell(i);
                rests[slot * MaxMarks + i] = search.Rest(i);
            }
            cursor = (cursor + 1) % targetCount;
            if (cursor == 0) Cycles++;
            Revision++;
            return true;
        }

        /// <summary>Runs slices until the list holds a find or <paramref name="budget"/> cells are spent (first answer after building).</summary>
        public void Prime<TSource>(TSource source, int budget) where TSource : IOreSource
        {
            while (budget > 0 && Count == 0 && targetCount > 0 && Cycles == 0)
            {
                int slice = Math.Min(budget, FrameBudget * 4);
                Step(source, slice);
                budget -= slice;
            }
        }

        /// <summary>
        /// Instant answer: the nearest stored find from <paramref name="from"/> (planet-local) that still exists; without
        /// one, a sampled ore bearing within <see cref="FallbackRange"/>. False if neither finds anything.
        /// </summary>
        public bool TryNearest<TSource>(TSource source, Vector3 from, out SurveyFind find) where TSource : IOreSource
        {
            find = default;
            float best = float.MaxValue;
            int bestSlot = -1, bestIndex = -1;
            for (int slot = 0; slot < targetCount; slot++)
            for (int i = 0; i < counts[slot]; i++)
            {
                var cell = cells[slot * MaxMarks + i];
                float d = (new Vector3(cell.x + .5f, cell.y + .5f, cell.z + .5f) - from).sqrMagnitude;
                if (d >= best || source.MaterialAt(cell) != targets[slot]) continue;
                best = d;
                bestSlot = slot;
                bestIndex = i;
            }
            if (bestSlot >= 0)
            {
                find = new SurveyFind(targets[bestSlot], cells[bestSlot * MaxMarks + bestIndex], rests[bestSlot * MaxMarks + bestIndex], from);
                return true;
            }
            var bearing = OreBearing.Find(source, from, FallbackRange);
            if (!bearing.Found) return false;
            find = new SurveyFind(bearing.Material, bearing.Cell, search.CountRest(source, bearing.Cell, bearing.Material), from);
            return true;
        }

        /// <summary>
        /// Level 2 marks: the up to <see cref="MaxMarks"/> nearest stored finds that still exist, nearest first, written to
        /// <paramref name="buffer"/>. Returns the count. No allocation.
        /// </summary>
        public int Marks<TSource>(TSource source, Vector3 from, SurveyFind[] buffer) where TSource : IOreSource
        {
            if (buffer == null) return 0;
            int wanted = Math.Min(buffer.Length, MaxMarks), found = 0;
            float last = -1;
            int lastSlot = -1, lastIndex = -1;
            while (found < wanted)
            {
                float best = float.MaxValue;
                int bestSlot = -1, bestIndex = -1;
                for (int slot = 0; slot < targetCount; slot++)
                for (int i = 0; i < counts[slot]; i++)
                {
                    var cell = cells[slot * MaxMarks + i];
                    float d = (new Vector3(cell.x + .5f, cell.y + .5f, cell.z + .5f) - from).sqrMagnitude;
                    // Strictly after the previous mark in (distance, slot, index) order: each find once.
                    bool after = d > last || (d == last && (slot > lastSlot || (slot == lastSlot && i > lastIndex)));
                    if (!after || d >= best || source.MaterialAt(cell) != targets[slot]) continue;
                    best = d;
                    bestSlot = slot;
                    bestIndex = i;
                }
                if (bestSlot < 0) break;
                buffer[found++] = new SurveyFind(targets[bestSlot], cells[bestSlot * MaxMarks + bestIndex],
                    rests[bestSlot * MaxMarks + bestIndex], from);
                last = best;
                lastSlot = bestSlot;
                lastIndex = bestIndex;
            }
            return found;
        }
    }
}
