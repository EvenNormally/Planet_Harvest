using System;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Fixed geometry of one ramp in its own frame: elevator-local turned by the ramp yaw, +z away from the tower,
    /// +y the platform's up axis, planet centre at (0, -<see cref="PlanetRadius"/>, 0).
    /// </summary>
    public readonly struct BridgeGeometry
    {
        /// <summary>First hinge: pivot of the straight module at the connector.</summary>
        public readonly Vector3 Hinge;
        public readonly float StraightLength;
        /// <summary>Second hinge to the ramp foot, unpitched (the model's ramp slopes down by itself).</summary>
        public readonly Vector3 RampVector;
        /// <summary>Distance of the frame origin from the planet centre.</summary>
        public readonly float PlanetRadius;
        /// <summary>The foot rests this far below the ground so the walking surface meets it flush.</summary>
        public readonly float Lip;

        public BridgeGeometry(Vector3 hinge, float straightLength, Vector3 rampVector, float planetRadius, float lip)
        {
            if (!(straightLength > 0)) throw new ArgumentOutOfRangeException(nameof(straightLength));
            if (!(planetRadius > 0)) throw new ArgumentOutOfRangeException(nameof(planetRadius));
            Hinge = hinge;
            StraightLength = straightLength;
            RampVector = rampVector;
            PlanetRadius = planetRadius;
            Lip = lip;
        }
    }

    /// <summary>Outcome of laying a ramp against the terrain.</summary>
    public enum BridgeFit
    {
        /// <summary>The foot rests on the ground and nothing in between is buried.</summary>
        Laid,
        /// <summary>The ground is higher than the ramp can climb (the platform sank into a pit).</summary>
        GroundTooHigh,
        /// <summary>There is no ground within reach below the foot (a hole or a deep trench).</summary>
        GroundTooLow,
        /// <summary>The foot could touch the ground, but a hinge or a module would run through rock (a pit wall).</summary>
        Obstructed,
        /// <summary>
        /// The foot rests on the floor of a trench right in front of its end wall (#255: the stairs corridor dug out
        /// under a sunk platform): walking down would lead nowhere.
        /// </summary>
        DeadEnd
    }

    public struct BridgeLayout
    {
        public BridgeFit Fit;
        /// <summary>Pitches about the ramp's x axis in radians; positive tilts down (away from the deck).</summary>
        public float StraightPitch, RampPitch;
        public Vector3 SecondHinge, Foot;
        /// <summary>Radial height of the hinges above the ground (null = no ground found below).</summary>
        public float? FirstHingeHeight, SecondHingeHeight;
        public bool Laid => Fit == BridgeFit.Laid;
    }

    /// <summary>
    /// Lays one ramp of the elevator bridge (port of plan_chain in se_render.py, pure logic, EditMode tested). Every hinge
    /// pitches by the planet curvature at its position plus one common extra pitch, found by bisection so the foot touches
    /// the ground. The ground probe returns the radial height of a point above the terrain surface below it: negative
    /// inside rock, null when nothing is below within reach. A point inside rock therefore counts as buried (the old
    /// collider probe returned nothing there, and the solver pitched the ramp into the ground, ENTSCHEIDUNGEN.md #116).
    /// If the foot cannot rest on the ground, or a hinge or module would run through rock, the layout says why and the
    /// caller retracts the bridge (the grav lift takes over).
    /// </summary>
    public static class BridgePlanner
    {
        /// <summary>Common extra pitch searched by the bisection (rad): up to about 52° up and 34° down.</summary>
        public const float MinExtra = -.9f, MaxExtra = .6f;
        /// <summary>The straight tilts at most this much from the platform frame (≈ 29°).</summary>
        public const float MaxStraightPitch = .5f;
        /// <summary>The ramp bends at most this much against the straight (≈ 29°).</summary>
        public const float MaxBend = .5f;
        /// <summary>Foot clearance (m) still accepted after the bisection (the probe is not continuous).</summary>
        public const float FootTolerance = .35f;
        /// <summary>How deep the centre line of the straight / of the ramp may run below the ground surface (m).</summary>
        public const float StraightBuried = .4f, RampBuried = .6f;
        /// <summary>The last metres of the ramp before the foot are allowed to meet the ground.</summary>
        public const float FootZone = 2.5f;
        /// <summary>A foot with rock this much higher (m) <see cref="WallAhead"/> m in front of it stands before a wall.</summary>
        public const float WallRise = 2.5f, WallAhead = 3f;
        /// <summary>Spacing of the clearance samples along the modules (m).</summary>
        public const float SampleStep = 1;
        private const int Iterations = 40;
        /// <summary>Probe result treated as "far above the ground" when nothing is below.</summary>
        private const float NoGround = 1000;

        public static BridgeLayout Plan(in BridgeGeometry geometry, Func<Vector3, float?> heightAboveGround)
        {
            if (heightAboveGround == null) throw new ArgumentNullException(nameof(heightAboveGround));
            var g = geometry;
            float Clearance(float extra)
            {
                Run(g, extra, out _, out _, out _, out var end);
                float? h = heightAboveGround(end);
                return (h ?? NoGround) + g.Lip;
            }
            var layout = new BridgeLayout();
            float lo = MinExtra, hi = MaxExtra;
            if (Clearance(lo) < 0) layout.Fit = BridgeFit.GroundTooHigh;
            else if (Clearance(hi) > 0) layout.Fit = BridgeFit.GroundTooLow;
            else
            {
                for (int i = 0; i < Iterations; i++)
                {
                    float mid = (lo + hi) * .5f;
                    if (Clearance(mid) > 0) lo = mid; else hi = mid;
                }
                layout.Fit = BridgeFit.Laid;
            }
            float best = layout.Fit == BridgeFit.GroundTooHigh ? MinExtra : layout.Fit == BridgeFit.GroundTooLow ? MaxExtra : (lo + hi) * .5f;
            Run(g, best, out layout.StraightPitch, out layout.RampPitch, out layout.SecondHinge, out layout.Foot);
            layout.FirstHingeHeight = heightAboveGround(g.Hinge);
            layout.SecondHingeHeight = heightAboveGround(layout.SecondHinge);
            if (layout.Fit != BridgeFit.Laid) return layout;
            float? footHeight = heightAboveGround(layout.Foot);
            if (footHeight == null || Mathf.Abs(footHeight.Value + g.Lip) > FootTolerance)
            {
                layout.Fit = footHeight == null || footHeight.Value + g.Lip > 0 ? BridgeFit.GroundTooLow : BridgeFit.GroundTooHigh;
                return layout;
            }
            if (Buried(g.Hinge, layout.SecondHinge, StraightBuried, 0, heightAboveGround) ||
                Buried(layout.SecondHinge, layout.Foot, RampBuried, FootZone, heightAboveGround))
                layout.Fit = BridgeFit.Obstructed;
            else if (heightAboveGround(layout.Foot + new Vector3(0, 0, WallAhead)) is float ahead && ahead + g.Lip < -WallRise)
                layout.Fit = BridgeFit.DeadEnd;
            return layout;
        }

        /// <summary>Hinge chain for one extra pitch: straight from the first hinge, ramp from its end.</summary>
        public static void Run(in BridgeGeometry g, float extra, out float straightPitch, out float rampPitch,
            out Vector3 secondHinge, out Vector3 foot)
        {
            float radius = g.PlanetRadius;
            float Beta(Vector3 p) => Mathf.Atan2(p.z, p.y + radius);
            straightPitch = Mathf.Clamp(Beta(g.Hinge) + extra, -MaxStraightPitch, MaxStraightPitch);
            secondHinge = g.Hinge + Quaternion.Euler(straightPitch * Mathf.Rad2Deg, 0, 0) * new Vector3(0, 0, g.StraightLength);
            rampPitch = Mathf.Clamp(Beta(secondHinge) + extra, straightPitch - MaxBend, straightPitch + MaxBend);
            foot = secondHinge + Quaternion.Euler(rampPitch * Mathf.Rad2Deg, 0, 0) * g.RampVector;
        }

        /// <summary>How far beyond the first hinge the grav lift looks for a landing (m).</summary>
        public const float LandingSearch = 60;
        /// <summary>Largest height change over the 3 m in front of a landing point (m): the player must be able to stand.</summary>
        public const float LandingFlatness = .8f;
        /// <summary>Largest angle from the tower axis of a landing on the planet heart (degrees).</summary>
        public const float MaxLandingAngle = 100;

        /// <summary>
        /// Landing of the grav lift that replaces a retracted ramp (frame coordinates). <paramref name="skyGround"/> returns
        /// the first ground that a line through a point meets when it comes from the sky in the given direction, however
        /// deep the platform stands in its shaft (null = the line misses the planet). Walking outward along the ramp axis
        /// the lift takes the first level ground that is no lower than <paramref name="rimBelowDeck"/> under the deck (the
        /// rim of the pit, not its floor). Without such a rim, the first level ground beyond the planned foot (a trench
        /// around the ramp). Where nothing beside the platform is left, the first level ground beside the deck by angle
        /// (the planet heart). Null if there is no level ground at all.
        /// </summary>
        public static Vector3? FindLanding(in BridgeGeometry g, float deckHeight, float rimBelowDeck, Func<Vector3, Vector3, Vector3?> skyGround)
        {
            if (skyGround == null) throw new ArgumentNullException(nameof(skyGround));
            var centre = new Vector3(0, -g.PlanetRadius, 0);
            float deckRadius = Vector3.Distance(new Vector3(0, deckHeight, g.Hinge.z), centre);
            float plannedFoot = g.Hinge.z + g.StraightLength + g.RampVector.z;
            for (int pass = 0; pass < 2; pass++)
                for (float z = g.Hinge.z + 1; z <= g.Hinge.z + LandingSearch; z += 1)
                {
                    if (pass == 1 && z < plannedFoot) continue;
                    if (!Beside(z, out float radius, out _)) continue;
                    if (pass == 0 && radius < deckRadius - rimBelowDeck) continue;
                    // Level before and behind: the landing lies in the middle of 3 m, never on the very edge.
                    if (!Beside(z + 1.5f, out float next, out Vector3 point) || !Beside(z + 3, out float far, out _)) continue;
                    if (Mathf.Abs(next - radius) > LandingFlatness || Mathf.Abs(far - radius) > LandingFlatness) continue;
                    return point;
                }
            // By angle: the radial above the landing passes the deck plane beyond the first hinge.
            float deck = g.PlanetRadius + deckHeight;
            for (float angle = Mathf.Atan2(g.Hinge.z + 1, deck); angle <= MaxLandingAngle * Mathf.Deg2Rad; angle += 1 / deck)
            {
                if (!Below(angle, out float radius, out _) || radius < 1) continue;
                if (!Below(angle + 1.5f / radius, out float next, out Vector3 point) || !Below(angle + 3 / radius, out float far, out _)) continue;
                if (Mathf.Abs(next - radius) > LandingFlatness || Mathf.Abs(far - radius) > LandingFlatness) continue;
                return point;
            }
            return null;

            bool Beside(float z, out float radius, out Vector3 point) =>
                Ground(new Vector3(0, deckHeight, z), Vector3.down, out radius, out point);

            bool Below(float angle, out float radius, out Vector3 point)
            {
                var up = new Vector3(0, Mathf.Cos(angle), Mathf.Sin(angle));
                return Ground(centre + up, -up, out radius, out point);
            }

            bool Ground(Vector3 through, Vector3 down, out float radius, out Vector3 point)
            {
                var hit = skyGround(through, down);
                point = hit ?? default;
                radius = hit == null ? 0 : Vector3.Distance(point, centre);
                return hit != null;
            }
        }

        /// <summary>True if the segment's centre line runs deeper than <paramref name="allowed"/> into the ground.</summary>
        private static bool Buried(Vector3 from, Vector3 to, float allowed, float skipAtEnd, Func<Vector3, float?> heightAboveGround)
        {
            float length = Vector3.Distance(from, to);
            for (float s = 0; s <= length - skipAtEnd + 1e-3f; s += SampleStep)
            {
                float? h = heightAboveGround(Vector3.Lerp(from, to, length < 1e-4f ? 0 : s / length));
                if (h != null && h.Value < -allowed) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Path of a grav lift ride (pure): up at the start to a common height above both ends, across, and down at the end.
    /// Ends are the rider's body centre; the path is evaluated by distance. An end on the deck rises along the platform
    /// axis (its shaft), an end on the ground radially: a zero up vector means radial.
    /// </summary>
    public static class GravLiftPath
    {
        /// <summary>The ride passes this far above the higher of the two ends (m).</summary>
        public const float Clearance = 2.5f;
        /// <summary>Ride speed (m/s); long rides out of a deep shaft go faster so none takes longer than <see cref="LongestRide"/> s.</summary>
        public const float Speed = 7, LongestRide = 14;

        public static float SpeedFor(float length) => Mathf.Max(Speed, length / LongestRide);

        public static float Length(Vector3 from, Vector3 to, Vector3 centre, Vector3 fromUp = default, Vector3 toUp = default)
        {
            Corners(from, to, centre, out var a, out var b, fromUp, toUp);
            return Vector3.Distance(from, a) + Across(a, b, centre) + Vector3.Distance(b, to);
        }

        /// <summary>Point after <paramref name="distance"/> metres; <paramref name="done"/> once the end is reached.</summary>
        public static Vector3 At(Vector3 from, Vector3 to, Vector3 centre, float distance, out bool done,
            Vector3 fromUp = default, Vector3 toUp = default)
        {
            Corners(from, to, centre, out var a, out var b, fromUp, toUp);
            float rise = Vector3.Distance(from, a), across = Across(a, b, centre), fall = Vector3.Distance(b, to);
            done = distance >= rise + across + fall;
            if (distance <= rise) return Vector3.MoveTowards(from, a, distance);
            distance -= rise;
            if (distance <= across)
            {
                // Across at constant height above the planet centre (an arc, not a chord through the ground).
                float t = across < 1e-4f ? 1 : distance / across;
                float r = Vector3.Distance(a, centre);
                return centre + Vector3.Slerp(a - centre, b - centre, t).normalized * r;
            }
            distance -= across;
            return Vector3.MoveTowards(b, to, Mathf.Min(distance, fall));
        }

        private static float Across(Vector3 a, Vector3 b, Vector3 centre) =>
            Vector3.Angle(a - centre, b - centre) * Mathf.Deg2Rad * Vector3.Distance(a, centre);

        /// <summary>Top corners of the ride: above the start and above the end, at the common height.</summary>
        public static void Corners(Vector3 from, Vector3 to, Vector3 centre, out Vector3 a, out Vector3 b,
            Vector3 fromUp = default, Vector3 toUp = default)
        {
            float top = Mathf.Max(Vector3.Distance(from, centre), Vector3.Distance(to, centre)) + Clearance;
            a = Rise(from, fromUp, centre, top);
            b = Rise(to, toUp, centre, top);
        }

        /// <summary>Where a line from <paramref name="point"/> along <paramref name="up"/> reaches the height <paramref name="top"/>.</summary>
        private static Vector3 Rise(Vector3 point, Vector3 up, Vector3 centre, float top)
        {
            Vector3 offset = point - centre;
            if (up.sqrMagnitude < 1e-6f) return centre + offset.normalized * top;
            up.Normalize();
            float b = Vector3.Dot(offset, up);
            return point + up * (-b + Mathf.Sqrt(Mathf.Max(0, b * b - offset.sqrMagnitude + top * top)));
        }
    }
}
