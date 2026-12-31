using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>Ray queries against the terrain only (buildings, vehicles and decoration never count as ground).</summary>
    public interface IPlacementGround
    {
        /// <summary>First terrain hit along a ray, distance and surface normal.</summary>
        bool Cast(Vector3 origin, Vector3 direction, float distance, out float hitDistance, out Vector3 normal);
    }

    /// <summary>What the player wants to place: the aimed terrain point, the yaw and where the request came from.</summary>
    public struct PlacementRequest
    {
        public PlacementFootprint Footprint;
        /// <summary>Aimed terrain point (world).</summary>
        public Vector3 Target;
        /// <summary>Surface normal at the aimed point; zero when unknown (no wall/ceiling test then).</summary>
        public Vector3 HitNormal;
        public Vector3 PlanetCentre;
        /// <summary>Reference forward (world) that yaw 0 points along after projection, normally the planet's forward.</summary>
        public Vector3 ReferenceForward;
        /// <summary>Rotation around the local up in degrees.</summary>
        public float Yaw;
        /// <summary>Eye of the builder for the reach test; ignored when <see cref="MaxReach"/> is 0.</summary>
        public Vector3 Viewer;
        public float MaxReach;
        public bool InAir;
    }

    /// <summary>Outcome of a placement check. <see cref="Reason"/> is a localization key (null when valid).</summary>
    public struct PlacementResult
    {
        public bool Valid;
        public string Reason;
        public object Argument;
        /// <summary>Pose of the object's foot (local y = 0 is the floor the object stands on).</summary>
        public Pose Pose;
        /// <summary>Foundation reaching from y = 0 down to below the lowest contact (0 = none needed).</summary>
        public float FoundationDepth;
        public float SlopeDegrees, Roughness, Highest, Lowest;
        public int Contacts, Samples;

        public Vector3 Up => Pose.rotation * Vector3.up;

        public static PlacementResult Invalid(string reason, object argument = null) =>
            new PlacementResult { Valid = false, Reason = reason, Argument = argument };

        public PlacementResult Reject(string reason, object argument = null)
        {
            var copy = this;
            copy.Valid = false;
            copy.Reason = reason;
            copy.Argument = argument;
            return copy;
        }
    }

    /// <summary>
    /// One placement rule set for every placeable object (elevator base, pads, pump, hopper, masts, robot, vehicles,
    /// decoration). Pure calculation over an <see cref="IPlacementGround"/>: deterministic, so host and guest get the
    /// same pose for the same request, and testable without a scene.
    /// <para>Steps: wall/ceiling test at the aimed point → reach → frame on the radial planet up with yaw → free space
    /// above → multi-point ground probe along the frame's up → least-squares ground plane (slope, roughness) →
    /// rest on the highest contact minus sink, foundation down to the lowest contact → extra rules (overlap,
    /// protected zones, chain rules) supplied by the caller.</para>
    /// </summary>
    public static class PlacementService
    {
        /// <summary>Extra depth of a foundation below the lowest contact (metres).</summary>
        public const float Skirt = .45f;
        /// <summary>Hit normals steeper than this (degrees from planet up) are walls; beyond 100° a ceiling.</summary>
        public const float WallAngle = 55, CeilingAngle = 100;
        /// <summary>How far above the footprint the ground rays start (metres above the aimed point).</summary>
        public const float ProbeAbove = 3;
        [ThreadStatic] private static List<Vector2> points;
        [ThreadStatic] private static List<float> heights;

        /// <summary>Frame of an object at <paramref name="foot"/>: radial up, yaw from the projected reference forward.</summary>
        public static Quaternion Frame(Vector3 foot, Vector3 planetCentre, Vector3 referenceForward, float yaw)
        {
            Vector3 up = foot - planetCentre;
            up = up.sqrMagnitude > 1e-6f ? up.normalized : Vector3.up;
            Vector3 forward = Vector3.ProjectOnPlane(referenceForward, up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(Vector3.right, up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(Vector3.forward, up);
            return Quaternion.AngleAxis(yaw, up) * Quaternion.LookRotation(forward.normalized, up);
        }

        public static PlacementResult Evaluate(in PlacementRequest request, IPlacementGround ground,
            IReadOnlyList<Func<PlacementResult, PlacementFootprint, PlacementResult>> rules = null)
        {
            var footprint = request.Footprint ?? throw new ArgumentNullException(nameof(request.Footprint));
            Vector3 up = request.Target - request.PlanetCentre;
            if (up.sqrMagnitude < 1e-6f) return PlacementResult.Invalid("place.noGround");
            up.Normalize();
            if (request.HitNormal.sqrMagnitude > .5f)
            {
                float angle = Vector3.Angle(request.HitNormal, up);
                if (angle > CeilingAngle) return PlacementResult.Invalid("place.ceiling");
                if (angle > WallAngle) return PlacementResult.Invalid("place.wall");
            }
            if (request.MaxReach > 0 && Vector3.Distance(request.Viewer, request.Target) > request.MaxReach + footprint.Reach * .5f)
                return PlacementResult.Invalid("place.reach");
            Quaternion rotation = Frame(request.Target, request.PlanetCentre, request.ReferenceForward, request.Yaw);
            // Free space above the aimed point: a tunnel roof or cave ceiling right above means no building.
            if (footprint.Clearance > 0 && ground.Cast(request.Target + up * .25f, up, footprint.Clearance, out _, out _))
                return PlacementResult.Invalid("place.ceiling");

            if (request.InAir)
                return ApplyRules(new PlacementResult { Pose = new Pose(request.Target, rotation) }, footprint, rules);

            points ??= new List<Vector2>(128);
            heights ??= new List<float>(128);
            footprint.SamplePoints(points);
            heights.Clear();
            float top = Mathf.Max(ProbeAbove, footprint.MaxFoundation + 1);
            float reach = top + footprint.MaxFoundation + 2;
            float highest = float.MinValue, lowest = float.MaxValue;
            int contacts = 0;
            // Least-squares plane h = a x + b z + c over the contacts (normal equations, 3x3).
            double sxx = 0, sxz = 0, szz = 0, sx = 0, sz = 0, sh = 0, sxh = 0, szh = 0;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 p = points[i];
                Vector3 origin = request.Target + rotation * new Vector3(p.x, top, p.y);
                if (!ground.Cast(origin, -up, reach, out float distance, out _)) { heights.Add(float.NaN); continue; }
                float h = top - distance;
                heights.Add(h);
                contacts++;
                highest = Mathf.Max(highest, h);
                lowest = Mathf.Min(lowest, h);
                sxx += p.x * p.x; sxz += p.x * p.y; szz += p.y * p.y;
                sx += p.x; sz += p.y; sh += h; sxh += p.x * h; szh += p.y * h;
            }
            // A rejected result keeps a real pose (the aimed point in its frame): callers that fall back on it never get a
            // place at the origin without a rotation (QA-035 F-03).
            var result = new PlacementResult
            {
                Samples = points.Count, Contacts = contacts, Highest = highest, Lowest = lowest, Pose = new Pose(request.Target, rotation)
            };
            if (contacts == 0) return result.Reject("place.noGround");
            if (contacts < points.Count) return result.Reject("place.overhang");

            SolvePlane(contacts, sxx, sxz, szz, sx, sz, sh, sxh, szh, out float a, out float b, out float c);
            result.SlopeDegrees = Mathf.Atan(Mathf.Sqrt(a * a + b * b)) * Mathf.Rad2Deg;
            float rough = 0;
            for (int i = 0; i < points.Count; i++)
                rough = Mathf.Max(rough, Mathf.Abs(heights[i] - (a * points[i].x + b * points[i].y + c)));
            result.Roughness = rough;

            if (footprint.Align == PlacementAlign.SurfaceNormal)
            {
                // Small props lie on the averaged ground plane instead of the radial up.
                Vector3 localNormal = new Vector3(-a, 1, -b).normalized;
                Vector3 worldNormal = rotation * localNormal;
                Vector3 centre = request.Target + up * c;
                Quaternion tilted = Quaternion.FromToRotation(up, worldNormal) * rotation;
                result.Pose = new Pose(centre - worldNormal * footprint.Sink, tilted);
                if (result.SlopeDegrees > footprint.MaxSlope) return result.Reject("place.slope", Mathf.RoundToInt(result.SlopeDegrees));
                return ApplyRules(result, footprint, rules);
            }

            float floor = highest - footprint.Sink;
            float gap = floor - lowest;
            result.Pose = new Pose(request.Target + up * floor, rotation);
            if (result.SlopeDegrees > footprint.MaxSlope) return result.Reject("place.slope", Mathf.RoundToInt(result.SlopeDegrees));
            if (footprint.Foundation)
            {
                if (gap > footprint.MaxFoundation) return result.Reject("place.foundation", gap);
                result.FoundationDepth = gap > .05f ? gap + Skirt : 0;
            }
            else if (gap > footprint.MaxFoundation) return result.Reject("place.uneven");
            return ApplyRules(result, footprint, rules);
        }

        private static PlacementResult ApplyRules(PlacementResult result, PlacementFootprint footprint,
            IReadOnlyList<Func<PlacementResult, PlacementFootprint, PlacementResult>> rules)
        {
            result.Valid = true;
            if (rules == null) return result;
            for (int i = 0; i < rules.Count; i++)
            {
                result = rules[i](result, footprint);
                if (!result.Valid) return result;
            }
            return result;
        }

        private static void SolvePlane(int n, double sxx, double sxz, double szz, double sx, double sz, double sh,
            double sxh, double szh, out float a, out float b, out float c)
        {
            // | sxx sxz sx | |a|   |sxh|
            // | sxz szz sz | |b| = |szh|
            // | sx  sz  n  | |c|   |sh |
            double det = sxx * (szz * n - sz * sz) - sxz * (sxz * n - sz * sx) + sx * (sxz * sz - szz * sx);
            if (Math.Abs(det) < 1e-9)
            {
                a = b = 0;
                c = (float)(sh / n);
                return;
            }
            double da = sxh * (szz * n - sz * sz) - sxz * (szh * n - sz * sh) + sx * (szh * sz - szz * sh);
            double db = sxx * (szh * n - sh * sz) - sxh * (sxz * n - sz * sx) + sx * (sxz * sh - szh * sx);
            double dc = sxx * (szz * sh - szh * sz) - sxz * (sxz * sh - szh * sx) + sxh * (sxz * sz - szz * sx);
            a = (float)(da / det);
            b = (float)(db / det);
            c = (float)(dc / det);
        }

        /// <summary>
        /// Height of the ground below a local (x, z) point of a placed frame, along the frame's up and relative to its
        /// origin; false without terrain. Used by tests and by systems that re-check a confirmed pose.
        /// </summary>
        public static bool GroundHeight(IPlacementGround ground, Pose frame, float x, float z, out float height, float reach = 12)
        {
            Vector3 up = frame.rotation * Vector3.up;
            Vector3 origin = frame.position + frame.rotation * new Vector3(x, 0, z) + up * reach;
            bool hit = ground.Cast(origin, -up, reach * 2, out float distance, out _);
            height = hit ? reach - distance : 0;
            return hit;
        }
    }
}
