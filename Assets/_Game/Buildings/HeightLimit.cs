using System;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Height limit of everything built on the planet (pure, ENTSCHEIDUNGEN.md #182, #542): nothing may reach above the
    /// muzzle of the cannon as it stood at the landing, or above the original ground at its own place plus
    /// <see cref="GroundRoom"/>, whichever is higher. The limit never sinks with the platform.
    /// Distances are measured from the planet centre, the origin of planet-local space (radial gravity: world y is never "up").
    /// </summary>
    public static class HeightLimit
    {
        /// <summary>Overshoots up to this much (metres) are tolerated (float round trips).</summary>
        public const float Tolerance = .01f;

        /// <summary>
        /// Metres that may always be built above the original ground, however high it lies (six storeys: the tallest
        /// building measures 10.5 m, the rest is room for slopes and foundations).
        /// </summary>
        public const float GroundRoom = 24;

        /// <summary>
        /// Highest allowed radius at a place: the muzzle at landing height or the original surface there plus
        /// <see cref="GroundRoom"/>. An unknown muzzle (≤ 0) stays 0 = no limit.
        /// </summary>
        public static float TopRadiusAt(float muzzleRadius, float surfaceRadius) =>
            muzzleRadius > 0 ? Mathf.Max(muzzleRadius, surfaceRadius + GroundRoom) : 0;

        /// <summary>
        /// Largest distance from the planet centre over the 8 corners of an oriented box: local bounds
        /// <paramref name="boundsMin"/>..<paramref name="boundsMax"/> turned by <paramref name="rotationLocal"/> and moved to
        /// <paramref name="centreLocal"/> (all planet-local). Computed in double precision.
        /// </summary>
        public static float HighestRadius(Vector3 centreLocal, Quaternion rotationLocal, Vector3 boundsMin, Vector3 boundsMax)
        {
            double best = 0;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3((corner & 1) != 0 ? boundsMax.x : boundsMin.x,
                    (corner & 2) != 0 ? boundsMax.y : boundsMin.y,
                    (corner & 4) != 0 ? boundsMax.z : boundsMin.z);
                Vector3 offset = rotationLocal * local;
                double x = (double)centreLocal.x + offset.x, y = (double)centreLocal.y + offset.y, z = (double)centreLocal.z + offset.z;
                double distance = x * x + y * y + z * z;
                if (distance > best) best = distance;
            }
            return (float)Math.Sqrt(best);
        }

        /// <summary>
        /// True if <paramref name="highestRadius"/> lies more than <see cref="Tolerance"/> above
        /// <paramref name="topRadius"/>; <paramref name="over"/> = metres above the limit (0 when within).
        /// </summary>
        public static bool Exceeds(float highestRadius, float topRadius, out float over)
        {
            float difference = highestRadius - topRadius;
            if (difference > Tolerance)
            {
                over = difference;
                return true;
            }
            over = 0;
            return false;
        }
    }
}
