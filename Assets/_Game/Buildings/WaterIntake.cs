using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>Where a pump's intake reaches (static geometry of its place; the water line itself is not part of it).</summary>
    public struct WaterIntakeSpot
    {
        /// <summary>Index of the water body (order of the field's lakes), -1 = none in reach.</summary>
        public int Body;
        /// <summary>Lowest bed (radius) of that body within reach.</summary>
        public float Bed;
        /// <summary>Lowest water line (radius) the pump still draws from.</summary>
        public float FloorLevel;
        /// <summary>Fill of the body at <see cref="FloorLevel"/>: the pump leaves this share (0 = it can empty the body).</summary>
        public float FloorFill;
        /// <summary>Planet-local point on the bed where the intake ends (pipe and ripple display).</summary>
        public Vector3 Point;
        public bool Found => Body >= 0;
    }

    /// <summary>
    /// The intake rule of the pumps (pure): a pump draws from the nearest water body that has a bed point within its
    /// horizontal reach, down to the lowest bed it reaches there, and never from a water line deeper below its foot than
    /// its lift. A pump that reaches the body's deepest area (within <see cref="DeepestTolerance"/>) can empty it.
    /// Sampling is deterministic (rings around the pump), so host, guest and the preview agree.
    /// </summary>
    public static class WaterIntake
    {
        /// <summary>Directions per ring.</summary>
        public const int Spokes = 16;
        /// <summary>Most rings (the ring distance grows with the reach).</summary>
        public const int MaxRings = 15;
        /// <summary>Water left above the lowest reached bed (metres).</summary>
        public const float Margin = .05f;
        /// <summary>A reached bed this close to the body's deepest point counts as the deepest point.</summary>
        public const float DeepestTolerance = 1.5f;
        /// <summary>
        /// A pump whose floor would leave at most this share of its body can empty it: the last puddles run together
        /// (ENTSCHEIDUNGEN.md #490). Without it the stage that empties the sea would hang on finding the one deepest spot.
        /// </summary>
        public const float SumpShare = .02f;

        /// <summary>
        /// Probes the surroundings of a pump at <paramref name="position"/> (planet-local, its foot) with a horizontal
        /// <paramref name="reach"/> and a <paramref name="lift"/> (metres, infinity = none).
        /// </summary>
        public static WaterIntakeSpot Probe(IWaterBodies water, Vector3 position, float reach, float lift)
        {
            var spot = new WaterIntakeSpot { Body = -1 };
            float footRadius = position.magnitude;
            if (water == null || !(reach > 0) || footRadius < 1e-3f) return spot;
            Vector3 up = position / footRadius;
            Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 forward = Vector3.Cross(right, up);
            int rings = Mathf.Clamp(Mathf.CeilToInt(reach / 2f), 1, MaxRings);
            float step = reach / rings;
            // Nearest originally wet point decides the body (ring by ring, so "nearest" needs no sorting).
            for (int ring = 0; ring <= rings && spot.Body < 0; ring++)
            {
                int spokes = ring == 0 ? 1 : Spokes;
                for (int s = 0; s < spokes && spot.Body < 0; s++)
                {
                    Vector3 dir = Direction(up, right, forward, footRadius, ring * step, s);
                    int body = water.BodyAt(dir);
                    if (body >= 0 && water.GroundRadius(dir) < water.Top(body)) spot.Body = body;
                }
            }
            if (spot.Body < 0) return spot;
            spot.Bed = float.MaxValue;
            for (int ring = 0; ring <= rings; ring++)
            {
                int spokes = ring == 0 ? 1 : Spokes;
                for (int s = 0; s < spokes; s++)
                {
                    Vector3 dir = Direction(up, right, forward, footRadius, ring * step, s);
                    if (water.BodyAt(dir) != spot.Body) continue;
                    float ground = water.GroundRadius(dir);
                    if (ground >= water.Top(spot.Body) || ground >= spot.Bed) continue;
                    spot.Bed = ground;
                    spot.Point = dir * ground;
                }
            }
            float deepest = water.Bed(spot.Body);
            float floor = spot.Bed <= deepest + DeepestTolerance ? float.NegativeInfinity : spot.Bed + Margin;
            if (!float.IsPositiveInfinity(lift)) floor = Mathf.Max(floor, footRadius - lift);
            spot.FloorLevel = floor;
            spot.FloorFill = float.IsNegativeInfinity(floor) ? 0 : water.FillAt(spot.Body, floor);
            if (spot.FloorFill > 0 && spot.FloorFill <= SumpShare)
            {
                spot.FloorFill = 0;
                spot.FloorLevel = float.NegativeInfinity;
            }
            return spot;
        }

        /// <summary>True while the body's current water line lies above the pump's floor (it can draw now).</summary>
        public static bool Reaches(IWaterBodies water, in WaterIntakeSpot spot) =>
            water != null && spot.Found && water.Level(spot.Body) > spot.FloorLevel && water.Level(spot.Body) > water.Bed(spot.Body);

        /// <summary>
        /// Floating placement: the body under a footprint (centre and four corners, planet-local directions × radius) when
        /// all five lie over the same body with at least <paramref name="minDepth"/> of water now; -1 otherwise.
        /// </summary>
        public static int FloatBody(IWaterBodies water, Vector3 centre, Vector3 right, Vector3 forward, float halfX, float halfZ,
            float minDepth)
        {
            if (water == null) return -1;
            int body = -1;
            for (int k = 0; k < 5; k++)
            {
                Vector3 point = k == 4 ? centre
                    : centre + right * ((k & 1) == 0 ? -halfX : halfX) + forward * ((k & 2) == 0 ? -halfZ : halfZ);
                Vector3 dir = point.normalized;
                int at = water.BodyAt(dir);
                if (at < 0 || (body >= 0 && at != body)) return -1;
                body = at;
                if (water.Level(at) - water.GroundRadius(dir) < minDepth) return -1;
            }
            return body;
        }

        private static Vector3 Direction(Vector3 up, Vector3 right, Vector3 forward, float radius, float distance, int spoke)
        {
            if (distance <= 0) return up;
            float angle = spoke * (Mathf.PI * 2 / Spokes);
            Vector3 offset = (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * distance;
            return (up * radius + offset).normalized;
        }
    }
}
