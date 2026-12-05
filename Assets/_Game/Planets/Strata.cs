using System;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Geological layer of a cell, from its radial depth below the ORIGINAL local surface and its distance from the
    /// centre (never from the mined state, so a layer does not move while digging). Values are stable: append only.
    /// The hardness class of Topsoil..CoreShell is the numeric value (1..5); the heart is never minable.
    /// </summary>
    public enum Stratum : byte { None = 0, Topsoil = 1, Sediment = 2, Basalt = 3, Deep = 4, CoreShell = 5, Heart = 6 }

    /// <summary>
    /// Depth bounds of the layers of one planet. From a radius of about 120 m the bounds are absolute (4 / 13 / 40 m);
    /// smaller planets scale them with the crust thickness (radius minus core radius), so every layer exists on every
    /// planet and the bounds never shrink as the radius grows. Derived from the radius only: nothing is stored in the
    /// planet settings, so the world key and old worlds stay valid.
    /// </summary>
    public readonly struct StrataProfile
    {
        /// <summary>Absolute caps (m) and crust shares of the three depth bounds.</summary>
        public const float Floor1Cap = 4, Floor2Cap = 13, Floor3Cap = 40;
        public const float Floor1Share = .04f, Floor2Share = .13f, Floor3Share = .40f;

        /// <summary>Local depth (m) where Sediment, Basalt and Deep begin.</summary>
        public readonly float Floor1, Floor2, Floor3;
        /// <summary>Radius (m from the centre) of the core shell and of the heart inside it.</summary>
        public readonly float CoreRadius, HeartRadius;

        private StrataProfile(float floor1, float floor2, float floor3, float coreRadius, float heartRadius)
        {
            Floor1 = floor1;
            Floor2 = floor2;
            Floor3 = floor3;
            CoreRadius = coreRadius;
            HeartRadius = heartRadius;
        }

        /// <summary>Profile of a planet with the given mean radius, core and heart radius (metres).</summary>
        public static StrataProfile For(float planetRadius, float coreRadius, float heartRadius)
        {
            float crust = Mathf.Max(0, planetRadius - coreRadius);
            return new StrataProfile(Mathf.Min(Floor1Cap, Floor1Share * crust), Mathf.Min(Floor2Cap, Floor2Share * crust),
                Mathf.Min(Floor3Cap, Floor3Share * crust), coreRadius, heartRadius);
        }

        /// <summary>Profile with core and heart radius from the generator's own rules (same formulas as the field).</summary>
        public static StrataProfile For(float planetRadius) => For(planetRadius,
            EarthPlanetField.CoreRadiusFor(planetRadius), EarthPlanetField.HeartRadiusFor(planetRadius));

        /// <summary>
        /// Layer of a point: heart, then core shell (by radius), then by local depth. Monotone in both arguments (less
        /// radius or more depth never gives a shallower layer), which makes range estimates from bounds conservative.
        /// Negative depth (above the original surface, e.g. sediment plugs) counts as topsoil.
        /// </summary>
        public Stratum Classify(float localDepth, float radiusFromCentre)
        {
            if (radiusFromCentre < HeartRadius) return Stratum.Heart;
            if (radiusFromCentre < CoreRadius) return Stratum.CoreShell;
            if (localDepth < Floor1) return Stratum.Topsoil;
            if (localDepth < Floor2) return Stratum.Sediment;
            if (localDepth < Floor3) return Stratum.Basalt;
            return Stratum.Deep;
        }
    }

    /// <summary>
    /// Layer of every cell of one planet (pure, immutable, thread-safe, allocation-free queries). Earth planets read the
    /// untouched field at the cell centre (1-m cells); the analytic test sphere is radial. The map never looks at mined
    /// cells: digging does not change which layer a cell belongs to.
    /// </summary>
    public sealed class StrataMap
    {
        /// <summary>Extra metres on the surface bounds, so rounding and bilinear heights never make a range too narrow.</summary>
        private const float SurfaceMargin = .5f;
        /// <summary>Largest sub-box edge (cells) for which the field's surface bounds are used (the chunk size they serve).</summary>
        private const int RangeBlock = 16;

        private readonly EarthPlanetField field;
        private readonly float sphereRadius, cellSize;
        private readonly StrataProfile profile;

        public StrataProfile Profile => profile;

        /// <summary>Map of an earth planet: depth is <see cref="EarthPlanetField.Depth"/> at the cell centre.</summary>
        public StrataMap(EarthPlanetField field)
        {
            this.field = field ?? throw new ArgumentNullException(nameof(field));
            cellSize = 1;
            sphereRadius = field.Radius;
            profile = StrataProfile.For(field.Radius, field.CoreRadius, field.PlanetHeartRadius);
        }

        /// <summary>
        /// Map of the analytic test sphere (radius in cells, cell edge in metres). Core and heart follow the generator's
        /// rules for its radius in metres; the test sphere's voxel data has no heart, so only gates that use this map
        /// treat those central cells as sealed.
        /// </summary>
        public StrataMap(int radiusCells, float cellSize)
        {
            if (radiusCells < 1) throw new ArgumentOutOfRangeException(nameof(radiusCells));
            if (!(cellSize > 0)) throw new ArgumentOutOfRangeException(nameof(cellSize));
            this.cellSize = cellSize;
            sphereRadius = radiusCells * cellSize;
            profile = StrataProfile.For(sphereRadius);
        }

        /// <summary>Hardness class of a layer: the numeric value (Topsoil 1 .. CoreShell 5, None 0; the heart is sealed anyway).</summary>
        public static int Hardness(Stratum s) => (int)s;

        /// <summary>Layer of a cell (planet-local cell coordinates).</summary>
        public Stratum At(Vector3Int cell)
        {
            var centre = new Vector3((cell.x + .5f) * cellSize, (cell.y + .5f) * cellSize, (cell.z + .5f) * cellSize);
            float r = centre.magnitude;
            // Inside the core the depth does not matter (and is the costly part on earth planets).
            if (r < profile.CoreRadius) return profile.Classify(0, r);
            float depth = field != null ? field.Depth(centre) : sphereRadius - r;
            return profile.Classify(depth, r);
        }

        /// <summary>
        /// Conservative layer range of the cells from <paramref name="min"/> to <paramref name="max"/> (inclusive cell
        /// coordinates): every <see cref="At"/> in the box lies between both values (by enum order, shallow to deep); the
        /// range may be wider than the truth, never narrower. An empty box gives None for both.
        /// </summary>
        public void RangeOf(Vector3Int min, Vector3Int max, out Stratum shallowest, out Stratum deepest)
        {
            if (max.x < min.x || max.y < min.y || max.z < min.z)
            {
                shallowest = deepest = Stratum.None;
                return;
            }
            shallowest = Stratum.Heart;
            deepest = Stratum.None;
            if (field == null)
            {
                Accumulate(min, max, sphereRadius, sphereRadius, ref shallowest, ref deepest);
                return;
            }
            // The field's surface bounds are made for chunk-sized boxes; larger boxes are split.
            for (int x = min.x; x <= max.x; x += RangeBlock)
            for (int y = min.y; y <= max.y; y += RangeBlock)
            for (int z = min.z; z <= max.z; z += RangeBlock)
            {
                var lo = new Vector3Int(x, y, z);
                var hi = new Vector3Int(Math.Min(max.x, x + RangeBlock - 1), Math.Min(max.y, y + RangeBlock - 1),
                    Math.Min(max.z, z + RangeBlock - 1));
                field.SurfaceRange((Vector3)lo, (Vector3)(hi + Vector3Int.one), out float low, out float high);
                Accumulate(lo, hi, low - SurfaceMargin, high + SurfaceMargin, ref shallowest, ref deepest);
                // Stop early once nothing can widen the range any more.
                if (shallowest == Stratum.Topsoil && deepest == Stratum.Heart) return;
            }
        }

        /// <summary>Widens the range by one box of cells whose surface radius lies between the given bounds.</summary>
        private void Accumulate(Vector3Int lo, Vector3Int hi, float surfaceLow, float surfaceHigh,
            ref Stratum shallowest, ref Stratum deepest)
        {
            // Bounds of the cell centres in metres.
            float ax = (lo.x + .5f) * cellSize, ay = (lo.y + .5f) * cellSize, az = (lo.z + .5f) * cellSize;
            float bx = (hi.x + .5f) * cellSize, by = (hi.y + .5f) * cellSize, bz = (hi.z + .5f) * cellSize;
            float near = new Vector3(NearAxis(ax, bx), NearAxis(ay, by), NearAxis(az, bz)).magnitude;
            float far = new Vector3(Mathf.Max(Mathf.Abs(ax), Mathf.Abs(bx)), Mathf.Max(Mathf.Abs(ay), Mathf.Abs(by)),
                Mathf.Max(Mathf.Abs(az), Mathf.Abs(bz))).magnitude;
            // Shallowest point: farthest from the centre under the lowest surface; deepest: nearest under the highest.
            Stratum shallow = profile.Classify(surfaceLow - far, far);
            Stratum deep = profile.Classify(surfaceHigh - near, near);
            if (shallow < shallowest) shallowest = shallow;
            if (deep > deepest) deepest = deep;
        }

        /// <summary>Smallest absolute coordinate within [a, b] (0 if the interval contains the origin).</summary>
        private static float NearAxis(float a, float b) => a > 0 ? a : b < 0 ? -b : 0;
    }
}
