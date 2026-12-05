using System;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Highest hardness class a tool or machine may cut (<see cref="StrataMap.Hardness"/>), with a separate limit for
    /// brittle rock (the resonance fork's H4 for brittle stone). Brittle means the same materials the resonance fork cuts
    /// to its full reach (<see cref="AlienToolRules.ResonanceShare"/>).
    /// </summary>
    public readonly struct Clearance
    {
        public readonly byte Max;
        public readonly byte BrittleMax;

        /// <summary>Cuts nothing solid (every layer has hardness 1 or more).</summary>
        public static readonly Clearance None = new Clearance(0);
        /// <summary>Cuts every layer (systems and the default before the per-tool clearances are wired).</summary>
        public static readonly Clearance Unrestricted = new Clearance(255);

        public Clearance(int max) : this(max, max) { }

        public Clearance(int max, int brittleMax)
        {
            Max = (byte)Mathf.Clamp(max, 0, 255);
            BrittleMax = (byte)Mathf.Clamp(brittleMax, 0, 255);
        }

        /// <summary>True for brittle rock: the materials the resonance fork reaches with its full radius.</summary>
        public static bool IsBrittle(MaterialId material) => AlienToolRules.ResonanceShare(material) >= 1f;

        /// <summary>Highest hardness class allowed for a material.</summary>
        public int For(MaterialId material) => IsBrittle(material) ? BrittleMax : Max;

        /// <summary>Lower and higher of both limits (range pre-checks that do not know the material yet).</summary>
        public int Least => Math.Min(Max, BrittleMax);
        public int Most => Math.Max(Max, BrittleMax);
    }

    /// <summary>Verdict of <see cref="CellGate.Check"/>; Sealed is the planet heart.</summary>
    public enum Access : byte { Allowed, Air, Sealed, Protected, TooHard }

    /// <summary>
    /// The one rule every cutting path asks before removing a cell (Spieldesign/Plan 3.1): air or already removed, then
    /// the planet heart, then protection (foundations, elevator distance, work areas), then the layer hardness against
    /// the clearance. A plain value (no closure, no allocation per check); system paths (platform lowering, replication,
    /// developer mode) do not use it and keep removing through <c>VoxelData.TryRemove</c> as before.
    /// </summary>
    public readonly struct CellGate
    {
        private readonly StrataMap map;
        private readonly Clearance clearance;
        private readonly Predicate<Vector3Int> protect;
        private readonly bool restricts;

        /// <summary>
        /// Gate with a hardness test. A null map gives no hardness test (same as <see cref="Unrestricted"/>), so a planet
        /// without strata never blocks; <paramref name="protect"/> may be null (nothing protected).
        /// </summary>
        public CellGate(StrataMap map, Clearance clearance, Predicate<Vector3Int> protect)
        {
            this.map = map;
            this.clearance = clearance;
            this.protect = protect;
            restricts = map != null;
        }

        /// <summary>No hardness test, only air, heart and protection: exactly the rules of the paths before strata.</summary>
        public static CellGate Unrestricted(Predicate<Vector3Int> protect) => new CellGate(null, Clearance.Unrestricted, protect);

        /// <summary>True if the gate tests layers (false for <see cref="Unrestricted"/>).</summary>
        public bool Restricts => restricts;
        public Clearance Clearance => clearance;
        public StrataMap Map => map;

        /// <summary>Verdict for one cell in the order air, heart, protection, hardness.</summary>
        public Access Check(VoxelData data, Vector3Int cell) => Check(data, cell, restricts, out _);

        /// <summary>
        /// Same as <see cref="Check(VoxelData, Vector3Int)"/>; <paramref name="testStrata"/> false skips the layer lookup
        /// (callers whose <see cref="Survey"/> found no heart and nothing too hard), <paramref name="stratum"/> is the
        /// cell's layer when it was looked up, otherwise None.
        /// </summary>
        internal Access Check(VoxelData data, Vector3Int cell, bool testStrata, out Stratum stratum)
        {
            stratum = Stratum.None;
            if (data == null || !data.IsSolid(cell)) return Access.Air;
            if (data.IsHeart(cell)) return Access.Sealed;
            bool layered = testStrata && restricts;
            if (layered)
            {
                stratum = map.At(cell);
                if (stratum == Stratum.Heart) return Access.Sealed;
            }
            if (protect != null && protect(cell)) return Access.Protected;
            if (!layered) return Access.Allowed;
            return StrataMap.Hardness(stratum) <= clearance.For(data.MaterialAt(cell)) ? Access.Allowed : Access.TooHard;
        }

        /// <summary>
        /// Conservative verdict for a box of cells (inclusive bounds) from the layer range: <paramref name="allPass"/> if
        /// no cell can be refused for hardness and none can be heart (the per-cell layer lookup may be skipped),
        /// <paramref name="allRefused"/> if every cell is too hard or heart (nothing could be cut). Unrestricted gates:
        /// all pass, nothing refused.
        /// </summary>
        public void Survey(Vector3Int min, Vector3Int max, out bool allPass, out bool allRefused)
        {
            if (!restricts)
            {
                allPass = true;
                allRefused = false;
                return;
            }
            map.RangeOf(min, max, out var shallowest, out var deepest);
            if (shallowest == Stratum.None && deepest == Stratum.None)
            {
                // Empty box: nothing to test, nothing to refuse.
                allPass = true;
                allRefused = false;
                return;
            }
            allPass = deepest != Stratum.Heart && StrataMap.Hardness(deepest) <= clearance.Least;
            allRefused = shallowest == Stratum.Heart || StrataMap.Hardness(shallowest) > clearance.Most;
        }
    }
}
