using PlanetHarvest.Mining;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Progression
{
    /// <summary>Material lookup in planet-local cells (None = air or mined). Implemented by <see cref="VoxelOreSource"/>.</summary>
    public interface IOreSource
    {
        MaterialId MaterialAt(Vector3Int cell);
    }

    /// <summary>
    /// Adapter of the live voxel data; a struct, so the generic search does not box it. Cells the optional
    /// <c>skip</c> predicate names (protected cells: keep-out, pad foundation, B-13) read as air.
    /// </summary>
    public readonly struct VoxelOreSource : IOreSource
    {
        private readonly VoxelData data;
        private readonly System.Predicate<Vector3Int> skip;

        public VoxelOreSource(VoxelData data, System.Predicate<Vector3Int> skip = null)
        {
            this.data = data;
            this.skip = skip;
        }

        public MaterialId MaterialAt(Vector3Int cell) =>
            data == null || (skip != null && skip(cell)) ? MaterialId.None : data.MaterialAt(cell);
    }

    /// <summary>Result of an ore bearing.</summary>
    public readonly struct BearingResult
    {
        public readonly bool Found;
        /// <summary>Planet-local cell of the ore (its centre is cell + 0.5).</summary>
        public readonly Vector3Int Cell;
        public readonly MaterialId Material;
        /// <summary>Straight distance in metres from the search point to the cell centre.</summary>
        public readonly float Distance;
        /// <summary>
        /// Radial height difference in metres: distance of the search point from the planet centre minus that of the cell
        /// centre. Positive = the ore lies deeper (closer to the centre) than the player. Never world Y.
        /// </summary>
        public readonly float Depth;
        /// <summary>True if the hit is one of the preferred (contract) materials.</summary>
        public readonly bool Preferred;

        public BearingResult(Vector3Int cell, MaterialId material, float distance, float depth, bool preferred)
        {
            Found = true;
            Cell = cell;
            Material = material;
            Distance = distance;
            Depth = depth;
            Preferred = preferred;
        }

        public static BearingResult None => default;
    }

    /// <summary>
    /// Ore bearing (skill "sense.bearing", key X together with the sonar): the nearest ore cell around a planet-local point,
    /// sampled every <see cref="Step"/> cells like the sonar, with distance and RADIAL depth (planet centre = local origin).
    /// Stage 2 passes the materials of the current contract as preferred: the nearest preferred ore wins over a nearer
    /// other ore. Ore = terrain material except the bulk materials (regolith, stone, soil) and the planet heart. Pure and
    /// allocation-free.
    /// </summary>
    public static class OreBearing
    {
        /// <summary>Sampling step in cells (same grid as the sonar).</summary>
        public const int Step = 2;
        /// <summary>Seconds the HUD shows the marker and arrow.</summary>
        public const float MarkerSeconds = 8;

        /// <summary>Ore in the sense of the bearing and the sonar: no bulk material, no heart, no water or plants.</summary>
        public static bool IsOre(MaterialId material) => material.IsTerrain() && material != MaterialId.Stone &&
            material != MaterialId.Soil && material != MaterialId.Regolith;

        /// <summary>
        /// Writes the ore materials the current contract still needs into <paramref name="buffer"/> (stage 2 preference).
        /// Returns the count. Allocation-free; a buffer of <see cref="HarvestInventory.MaterialSlots"/> always suffices.
        /// </summary>
        public static int ContractPreference(EarthFreight freight, MaterialId[] buffer)
        {
            var contract = freight?.Contracts.Current;
            if (contract == null || buffer == null) return 0;
            int count = 0;
            var requirements = contract.Requirements;
            for (int i = 0; i < requirements.Count && count < buffer.Length; i++)
            {
                var material = requirements[i].Material;
                if (IsOre(material) && freight.NeededForContract(material) > 0) buffer[count++] = material;
            }
            return count;
        }

        /// <summary>
        /// Nearest ore within <paramref name="range"/> metres of <paramref name="local"/> (planet-local position, centre at
        /// the origin). With preferred materials (<paramref name="preferredCount"/> &gt; 0) the nearest preferred ore is
        /// returned if one is in range, otherwise the nearest ore of any kind.
        /// </summary>
        public static BearingResult Find<TSource>(TSource source, Vector3 local, float range, MaterialId[] preferred = null,
            int preferredCount = 0) where TSource : IOreSource
        {
            if (!(range > 0)) return BearingResult.None;
            if (preferred == null) preferredCount = 0;
            else if (preferredCount > preferred.Length) preferredCount = preferred.Length;
            var centre = Vector3Int.FloorToInt(local);
            int r = Mathf.CeilToInt(range);
            float limit = range * range;
            float bestAny = limit, bestPreferred = limit;
            var anyCell = Vector3Int.zero;
            var preferredCell = Vector3Int.zero;
            var anyMaterial = MaterialId.None;
            var preferredMaterial = MaterialId.None;
            for (int x = -r; x <= r; x += Step)
            for (int y = -r; y <= r; y += Step)
            for (int z = -r; z <= r; z += Step)
            {
                var cell = new Vector3Int(centre.x + x, centre.y + y, centre.z + z);
                var mid = new Vector3(cell.x + .5f, cell.y + .5f, cell.z + .5f);
                float d = (mid - local).sqrMagnitude;
                if (d >= bestAny && (preferredCount == 0 || d >= bestPreferred)) continue;
                var material = source.MaterialAt(cell);
                if (!IsOre(material)) continue;
                if (d < bestAny)
                {
                    bestAny = d;
                    anyCell = cell;
                    anyMaterial = material;
                }
                if (preferredCount > 0 && d < bestPreferred && IsPreferred(material, preferred, preferredCount))
                {
                    bestPreferred = d;
                    preferredCell = cell;
                    preferredMaterial = material;
                }
            }
            if (preferredMaterial != MaterialId.None) return Result(local, preferredCell, preferredMaterial, bestPreferred, true);
            if (anyMaterial != MaterialId.None) return Result(local, anyCell, anyMaterial, bestAny, false);
            return BearingResult.None;
        }

        /// <summary>Radial depth of a planet-local cell below a planet-local point (positive = deeper).</summary>
        public static float RadialDepth(Vector3 local, Vector3Int cell) =>
            local.magnitude - new Vector3(cell.x + .5f, cell.y + .5f, cell.z + .5f).magnitude;

        private static BearingResult Result(Vector3 local, Vector3Int cell, MaterialId material, float squared, bool preferred) =>
            new BearingResult(cell, material, Mathf.Sqrt(squared), RadialDepth(local, cell), preferred);

        private static bool IsPreferred(MaterialId material, MaterialId[] preferred, int count)
        {
            for (int i = 0; i < count; i++) if (preferred[i] == material) return true;
            return false;
        }
    }
}
