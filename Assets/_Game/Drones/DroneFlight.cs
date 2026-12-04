using UnityEngine;

namespace PlanetHarvest.Drones
{
    /// <summary>
    /// Scene queries a drone needs, answered by the host scene (planet-local points, metres from the planet centre).
    /// Tests pass simple stand-ins.
    /// </summary>
    public interface IDroneWorld
    {
        /// <summary>Highest terrain radius (distance from the planet centre) along the great circle between two points.</summary>
        float HighestTerrain(Vector3 from, Vector3 to);
        /// <summary>True if the straight segment crosses no solid voxel (sight check before a descent).</summary>
        bool LineClear(Vector3 from, Vector3 to);
    }

    /// <summary>
    /// Pure drone motion around the planet centre (planet-local coordinates). "Up" is always the direction away from the
    /// centre; world Y is never used. Climbs and descents are radial, cruise follows the great circle at constant radius.
    /// </summary>
    public static class DroneFlight
    {
        /// <summary>Radial up at a point; a stable fallback axis at the exact centre.</summary>
        public static Vector3 Up(Vector3 position)
        {
            float length = position.magnitude;
            return length > 1e-4f ? position / length : Vector3.right;
        }

        /// <summary>Cruise radius for a route: 10 m above its highest terrain, never below either end point.</summary>
        public static float CruiseRadius(float highestTerrain, Vector3 from, Vector3 to) =>
            Mathf.Max(highestTerrain + DroneSettings.CruiseClearance, Mathf.Max(from.magnitude, to.magnitude));

        /// <summary>Moves radially towards <paramref name="radius"/>; true when it is reached.</summary>
        public static bool Climb(ref Vector3 position, float radius, float step)
        {
            Vector3 up = Up(position);
            float next = Mathf.MoveTowards(position.magnitude, radius, Mathf.Max(0, step));
            position = up * next;
            return Mathf.Abs(next - radius) <= DroneSettings.Arrival;
        }

        /// <summary>
        /// Moves along the great circle towards the direction of <paramref name="goal"/> at constant
        /// <paramref name="radius"/> (arc length <paramref name="step"/>); true when above the goal.
        /// </summary>
        public static bool Cruise(ref Vector3 position, Vector3 goal, float radius, float step)
        {
            // Own rotation instead of Vector3.RotateTowards: that one treats directions with a dot above 1 − 1e-5 as equal
            // and then only moves by the magnitude delta (0 here), so a drone 5–12 cm off its goal never arrived.
            Vector3 from = Up(position), to = Up(goal);
            float move = Mathf.Max(0, step) / Mathf.Max(radius, 1f);
            Vector3 axis = Vector3.Cross(from, to);
            float angle = Mathf.Atan2(axis.magnitude, Vector3.Dot(from, to));
            Vector3 next;
            if (angle <= move) next = to;
            else
            {
                // Exactly opposite directions: any great circle will do.
                if (axis.sqrMagnitude < 1e-12f)
                    axis = Vector3.Cross(from, Mathf.Abs(from.x) < .9f ? Vector3.right : Vector3.forward);
                next = Quaternion.AngleAxis(move * Mathf.Rad2Deg, axis.normalized) * from;
            }
            position = next.normalized * radius;
            return angle <= move || (position - to * radius).sqrMagnitude <= DroneSettings.Arrival * DroneSettings.Arrival;
        }

        /// <summary>Straight move towards <paramref name="goal"/>; true on arrival.</summary>
        public static bool Move(ref Vector3 position, Vector3 goal, float step)
        {
            position = Vector3.MoveTowards(position, goal, Mathf.Max(0, step));
            return (position - goal).sqrMagnitude <= DroneSettings.Arrival * DroneSettings.Arrival;
        }

        /// <summary>
        /// Approach direction <paramref name="index"/> (0..5) at a hover point: straight down from above first, then four
        /// slanted ones (45°) and finally a shallow one from the side of <paramref name="home"/>. Tangents come from the
        /// direction home, so the set does not depend on world axes (a fixed fallback only at a degenerate home).
        /// </summary>
        public static Vector3 ApproachDirection(Vector3 hover, Vector3 home, int index)
        {
            Vector3 up = Up(hover);
            Vector3 toward = Vector3.ProjectOnPlane(home - hover, up);
            if (toward.sqrMagnitude < 1e-6f) toward = Vector3.ProjectOnPlane(Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward, up);
            Vector3 t1 = toward.normalized;
            Vector3 t2 = Vector3.Cross(up, t1);
            switch (index)
            {
                case 0: return up;
                case 1: return (up + t1).normalized;
                case 2: return (up - t1).normalized;
                case 3: return (up + t2).normalized;
                case 4: return (up - t2).normalized;
                default: return (up * .25f + t1).normalized;
            }
        }

        /// <summary>
        /// Where a descent along <paramref name="direction"/> starts: on the line from the hover point, high enough to
        /// reach the cruise radius for steep directions, at least <see cref="DroneSettings.MinApproach"/> away.
        /// </summary>
        public static Vector3 ApproachPoint(Vector3 hover, Vector3 direction, float cruiseRadius)
        {
            float rise = Vector3.Dot(direction, Up(hover));
            float climb = Mathf.Max(0, cruiseRadius - hover.magnitude);
            float distance = rise > .3f ? climb / rise : climb;
            return hover + direction * Mathf.Max(distance, DroneSettings.MinApproach);
        }

        /// <summary>Point at cruise radius above an approach point (where the cruise ends).</summary>
        public static Vector3 CruisePoint(Vector3 approach, float cruiseRadius) =>
            Up(approach) * Mathf.Max(cruiseRadius, approach.magnitude);

        /// <summary>
        /// Picks the first clear approach (both legs: cruise point → approach point → hover point). Without a world every
        /// approach is clear. Returns the index or -1 when all <see cref="DroneSettings.ApproachDirections"/> are blocked.
        /// </summary>
        public static int ChooseApproach(IDroneWorld world, Vector3 hover, Vector3 home, float cruiseRadius, out Vector3 approach)
        {
            for (int i = 0; i < DroneSettings.ApproachDirections; i++)
            {
                Vector3 direction = ApproachDirection(hover, home, i);
                Vector3 point = ApproachPoint(hover, direction, cruiseRadius);
                Vector3 top = CruisePoint(point, cruiseRadius);
                if (world != null && (!world.LineClear(top, point) || !world.LineClear(point, hover))) continue;
                approach = point;
                return i;
            }
            approach = hover;
            return -1;
        }
    }
}
