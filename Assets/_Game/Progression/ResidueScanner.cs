using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Late-game helper from chapter 6: finds the nearest remaining solid cell so the campaign never fails on an
    /// invisible crumb. Scans cubic shells outward from the origin and stops at the first shell with a hit.
    /// </summary>
    public static class ResidueScanner
    {
        /// <summary>
        /// Mined share from which the scanner works even with open contracts: the goal is the mined planet
        /// (ENTSCHEIDUNGEN.md #104), so the last crumbs must be findable without finishing the contract chain.
        /// </summary>
        public const double MinedShare = .9;

        public static bool Unlocked(EarthFreight freight, double minedFraction = 0) =>
            freight.Contracts.AllComplete || minedFraction >= MinedShare;

        /// <summary>
        /// Plan 3.3: the scanner works after the alloy smelter stage (StageGate.AlloySmelter) with a limited search radius (stage 0) and planet-wide once the
        /// old rule (<see cref="Unlocked"/>) holds.
        /// </summary>
        public static bool Available(EarthFreight freight, double minedFraction = 0) => freight != null &&
            (Unlocked(freight, minedFraction) || freight.CompletedContracts >= Player.HandToolCatalog.ScannerUnlockContracts);

        /// <summary>Search radius in cells: planet-wide (<paramref name="planetRadius"/> × 2) or the stage-0 radius.</summary>
        public static int SearchRadius(EarthFreight freight, double minedFraction, int planetRadius) =>
            freight != null && Unlocked(freight, minedFraction) ? planetRadius * 2
                : Mathf.Min(planetRadius * 2, Player.HandToolCatalog.ScannerRadius);

        /// <summary>Scanner stage from which the message names layer, hardness and depth (Plan 3.3, stage 2).</summary>
        public const int LayerReportLevel = 2;
        /// <summary>Scanner stage from which R chooses a material filter (Plan 3.3, stage 1).</summary>
        public const int FilterLevel = 1;
        /// <summary>Scanner stage from which a scan marks up to three finds with their remaining amount (Plan 3.3, stage 3).</summary>
        public const int MarkerLevel = 3;

        /// <summary>Filter choices in R order: everything (None), then every terrain material (never the heart).</summary>
        private static readonly MaterialId[] Filters =
        {
            MaterialId.None, MaterialId.Regolith, MaterialId.Stone, MaterialId.Soil, MaterialId.IronOre, MaterialId.CopperOre,
            MaterialId.Quartz, MaterialId.Crystal, MaterialId.Gold, MaterialId.Titanium, MaterialId.AlienAlloy, MaterialId.CoreMaterial
        };

        /// <summary>Number of filter choices (everything plus each terrain material).</summary>
        public static int FilterCount => Filters.Length;

        /// <summary>The filter after <paramref name="current"/> in R order (an unknown value starts over at everything).</summary>
        public static MaterialId NextFilter(MaterialId current)
        {
            for (int i = 0; i < Filters.Length; i++)
                if (Filters[i] == current) return Filters[(i + 1) % Filters.Length];
            return Filters[0];
        }

        /// <summary>True if a cell's material counts as a find: any solid but the heart, or exactly the filter.</summary>
        public static bool Matches(MaterialId material, MaterialId filter) =>
            material != MaterialId.None && material != MaterialId.PlanetHeart && (filter == MaterialId.None || material == filter);

        /// <summary>
        /// Nearest remaining cell that can be mined: never air, the heart or a cell <paramref name="skip"/> names (keep-out,
        /// pad foundation; the same protection as <c>CellGate</c>, B-13). Hardness does not hide a find.
        /// </summary>
        public static bool TryFindNearest(VoxelData terrain, Vector3Int origin, int maxRadius, out Vector3Int nearest, out MaterialId material,
            System.Predicate<Vector3Int> skip = null)
        {
            nearest = default;
            material = MaterialId.None;
            if (terrain.SupportsChunkSearch)
            {
                // Large planet: search whole chunks from near to far instead of every cell of every shell.
                if (!terrain.TryNearestSolidByChunks(origin, maxRadius, out nearest, skip)) return false;
                material = terrain.MaterialAt(nearest);
                return true;
            }
            float best = float.MaxValue;
            for (int shell = 0; shell <= maxRadius; shell++)
            {
                for (int x = -shell; x <= shell; x++)
                for (int y = -shell; y <= shell; y++)
                for (int z = -shell; z <= shell; z++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Max(Mathf.Abs(y), Mathf.Abs(z))) != shell) continue;
                    var cell = origin + new Vector3Int(x, y, z);
                    var found = terrain.MaterialAt(cell);
                    if (found == MaterialId.None || found == MaterialId.PlanetHeart || (skip != null && skip(cell))) continue;
                    float distance = new Vector3(x, y, z).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    nearest = cell;
                    material = found;
                }
                // Anything in a later shell is at least `shell + 1` away; stop once that cannot beat the best hit.
                if (best <= (shell + 1) * (shell + 1)) return true;
            }
            return material != MaterialId.None;
        }
    }

    /// <summary>
    /// Residue scan with a material filter (scanner stage 1) and up to three finds with their remaining amount (stage 3),
    /// pure logic. Finds are chosen greedily by distance: the nearest matching cell, then the nearest one at least
    /// <see cref="MarkerSpacing"/> from it, then the nearest one clear of both. The search walks cubic shells outward from
    /// the origin and stops a pass once no later shell can hold a nearer cell (same rule as
    /// <see cref="ResidueScanner.TryFindNearest"/>). It runs in slices (<see cref="Step"/>), so a long search never
    /// freezes a frame, and gives up after <see cref="MaxVisits"/> visited cells; <see cref="Searched"/> then tells how
    /// far it got. The remaining amount of a find is the connected cells of its material, counted up to
    /// <see cref="RestCap"/>. Buffers are allocated once; a search allocates nothing.
    /// </summary>
    public sealed class ResidueSearch
    {
        /// <summary>Most finds one scan marks (stage 3).</summary>
        public const int MaxMarkers = 3;
        /// <summary>Smallest distance between two marked finds (m), so they are different spots.</summary>
        public const float MarkerSpacing = 8;
        /// <summary>The remaining amount is counted up to this many cells ("500+").</summary>
        public const int RestCap = 500;
        /// <summary>Cells one search visits at most before it reports what it found so far.</summary>
        public const int MaxVisits = 1500000;

        private static readonly Vector3Int[] Faces =
        {
            Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };

        private readonly Vector3Int[] cells = new Vector3Int[MaxMarkers];
        private readonly MaterialId[] materials = new MaterialId[MaxMarkers];
        private readonly int[] rests = new int[MaxMarkers];
        private readonly float[] distances = new float[MaxMarkers];
        private readonly Queue<Vector3Int> fill = new Queue<Vector3Int>(64);
        private readonly HashSet<Vector3Int> filled = new HashSet<Vector3Int>();

        private Vector3Int origin;
        private int maxRadius, wanted, visits, shell, x, y, z;
        private bool countRest;
        private float best;
        private Vector3Int bestCell;
        private MaterialId bestMaterial;

        /// <summary>True while a search has slices left.</summary>
        public bool Running { get; private set; }
        /// <summary>Finds so far (nearest first).</summary>
        public int Count { get; private set; }
        public MaterialId Filter { get; private set; }
        /// <summary>Radius (cells) searched completely in the last pass; the scan is sure there is nothing nearer.</summary>
        public int Searched { get; private set; }
        /// <summary>True if the search stopped at <see cref="MaxVisits"/> before reaching its radius.</summary>
        public bool Exhausted { get; private set; }
        /// <summary>True if the remaining amounts were counted (<see cref="Begin"/>).</summary>
        public bool CountsRest => countRest;

        public Vector3Int Cell(int index) => cells[index];
        public MaterialId Material(int index) => materials[index];
        /// <summary>Remaining amount of a find in cells (connected cells of its material, at most <see cref="RestCap"/>); 0 if not counted.</summary>
        public int Rest(int index) => rests[index];
        /// <summary>Distance of a find from the origin cell (cell centres, m).</summary>
        public float Distance(int index) => distances[index];

        /// <summary>
        /// Starts a search around <paramref name="from"/> within <paramref name="radius"/> cells (Chebyshev) for
        /// <paramref name="markers"/> finds (1–<see cref="MaxMarkers"/>) of <paramref name="filter"/> (None: any solid
        /// but the heart). <paramref name="rest"/> counts the remaining amount of every find.
        /// </summary>
        public void Begin(Vector3Int from, int radius, MaterialId filter, int markers, bool rest)
        {
            origin = from;
            maxRadius = Mathf.Max(0, radius);
            Filter = filter;
            wanted = Mathf.Clamp(markers, 1, MaxMarkers);
            countRest = rest;
            visits = 0;
            Count = 0;
            Searched = 0;
            Exhausted = false;
            for (int i = 0; i < MaxMarkers; i++) rests[i] = 0;
            StartPass(0);
            Running = true;
        }

        public void Cancel() => Running = false;

        /// <summary>
        /// Visits at most <paramref name="budget"/> cells. Returns true while the search still runs. Cheap tests (distance,
        /// spacing) come before the material lookup, so most visits of later shells cost no lookup at all.
        /// </summary>
        public bool Step<TSource>(TSource source, int budget) where TSource : IOreSource
        {
            while (Running && budget-- > 0)
            {
                if (visits >= MaxVisits)
                {
                    // Out of visits: a cell found in the unfinished pass is still a real find (maybe not the nearest).
                    Exhausted = true;
                    if (best < float.MaxValue) Record(source);
                    Finish();
                    break;
                }
                visits++;
                Visit(source);
                Advance(source);
            }
            return Running;
        }

        private void Visit<TSource>(TSource source) where TSource : IOreSource
        {
            int squared = x * x + y * y + z * z;
            if (squared >= best) return;
            var cell = new Vector3Int(origin.x + x, origin.y + y, origin.z + z);
            float spacing = MarkerSpacing * MarkerSpacing;
            for (int i = 0; i < Count; i++)
                if ((cells[i] - cell).sqrMagnitude < spacing) return;
            var material = source.MaterialAt(cell);
            if (!ResidueScanner.Matches(material, Filter)) return;
            best = squared;
            bestCell = cell;
            bestMaterial = material;
        }

        /// <summary>Next cell on the surface of the current shell; closes the shell and the pass when done.</summary>
        private void Advance<TSource>(TSource source) where TSource : IOreSource
        {
            bool face = x == -shell || x == shell || y == -shell || y == shell;
            // Inside the x/y rim only the two z faces belong to the shell.
            if (face) z++;
            else z = z == -shell ? shell : shell + 1;
            if (z <= shell) return;
            z = -shell;
            if (++y <= shell) return;
            y = -shell;
            if (++x <= shell) return;
            // Shell done: anything in a later shell is at least shell + 1 away.
            Searched = shell;
            if (best <= (shell + 1f) * (shell + 1f))
            {
                Accept(source);
                return;
            }
            if (shell >= maxRadius)
            {
                if (best < float.MaxValue) Accept(source);
                else Finish();
                return;
            }
            shell++;
            x = y = z = -shell;
        }

        private void Record<TSource>(TSource source) where TSource : IOreSource
        {
            if (Count >= MaxMarkers) return;
            cells[Count] = bestCell;
            materials[Count] = bestMaterial;
            distances[Count] = Mathf.Sqrt(best);
            rests[Count] = countRest ? CountRest(source, bestCell, bestMaterial) : 0;
            Count++;
        }

        private void Accept<TSource>(TSource source) where TSource : IOreSource
        {
            Record(source);
            if (Count >= wanted) { Finish(); return; }
            // Every later find is at least as far as this one; its shell is at least distance / √3.
            StartPass(Mathf.Min(maxRadius, Mathf.FloorToInt(Mathf.Sqrt(best / 3f))));
        }

        private void StartPass(int firstShell)
        {
            best = float.MaxValue;
            bestMaterial = MaterialId.None;
            shell = Mathf.Max(0, firstShell);
            x = y = z = -shell;
        }

        private void Finish()
        {
            Running = false;
            fill.Clear();
            filled.Clear();
        }

        /// <summary>Connected cells of <paramref name="material"/> around <paramref name="seed"/> (six faces), at most <see cref="RestCap"/>.</summary>
        public int CountRest<TSource>(TSource source, Vector3Int seed, MaterialId material) where TSource : IOreSource
        {
            fill.Clear();
            filled.Clear();
            if (source.MaterialAt(seed) != material) return 0;
            fill.Enqueue(seed);
            filled.Add(seed);
            int count = 0;
            while (fill.Count > 0 && count < RestCap)
            {
                var cell = fill.Dequeue();
                count++;
                foreach (var face in Faces)
                {
                    var next = cell + face;
                    if (filled.Add(next) && source.MaterialAt(next) == material) fill.Enqueue(next);
                }
            }
            fill.Clear();
            filled.Clear();
            return count;
        }
    }
}
