using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>One planned node of a route, planet-local.</summary>
    public struct RouteNode
    {
        public Vector3 Foot;
        /// <summary>Depth of its foundation (0 = none).</summary>
        public float Foundation;
        /// <summary>Set by the player (waypoint), not found by the planner.</summary>
        public bool Fixed;
        /// <summary>Why nothing can stand here (localization key), or null.</summary>
        public string Reason;
        public object Argument;
    }

    /// <summary>
    /// Asks whether a mast may stand near a planet-local point: its foot on the ground (also for most refusals, so the
    /// preview can show the place) and the reason, or null.
    /// </summary>
    public delegate RouteNode RouteSite(Vector3 local);

    public enum RouteEndKind { Open, Mast, Device }

    /// <summary>What a route ends at behind its last point.</summary>
    public struct RouteEnd
    {
        public RouteEndKind Kind;
        /// <summary>Foot of the mast, or inlet of the device (planet-local).</summary>
        public Vector3 At;
        /// <summary>Reach of the last mast into the device.</summary>
        public float Range;
        /// <summary>Height of a mast's emitter above its foot; the reach into a device is measured from there.</summary>
        public float Emitter;
        /// <summary>The start is a mast of this route itself (not a standing node): it may hand over alone, one mast is enough.</summary>
        public bool FromStart;

        public float Distance(Vector3 foot) => Vector3.Distance(foot + foot.normalized * Emitter, At);
    }

    /// <summary>
    /// Plans the masts of a route between points the player set (plan chapter 6.1; pure, no Unity scene). It finds places,
    /// never ways: between two points the masts stand on the great circle, only stepping aside where the ground refuses.
    /// Preview and host run the same call, so what was shown is what gets built.
    /// </summary>
    public static class RoutePlanner
    {
        /// <summary>Waypoints of one route, and masts it may have at most.</summary>
        public const int MaxPoints = 32, MaxNodes = 128;
        /// <summary>Share of the beam's range the planner uses, so uneven ground does not break a link later.</summary>
        public const float RangeShare = .9f;
        private static readonly float[] Aside = { 0, 1.5f, -1.5f, 3, -3 };
        /// <summary>Shorter steps that are tried when nothing beside the full one works.</summary>
        private static readonly float[] Shorter = { 1, .85f, .7f, .55f, .4f };

        /// <summary>
        /// Fills <paramref name="into"/> with the nodes after <paramref name="start"/> up to the last point, and on to
        /// <paramref name="end"/>. The first range is the one of the standing node the route begins at. Stops at the first
        /// place that cannot be solved: its node carries the reason. Returns true when the whole route stands.
        /// </summary>
        public static bool Plan(Vector3 start, IReadOnlyList<Vector3> points, float firstRange, float range, float spacing, RouteSite site,
            List<RouteNode> into, RouteEnd end = default)
        {
            if (site == null) throw new ArgumentNullException(nameof(site));
            into.Clear();
            Vector3 at = start;
            float reach = firstRange;
            int count = Math.Min(points.Count, MaxPoints);
            for (int p = 0; p < count; p++)
            {
                var goal = site(points[p]);
                goal.Fixed = true;
                if (goal.Reason == null && Vector3.Distance(at, goal.Foot) < spacing) goal.Reason = "place.tooClose";
                if (goal.Reason != null) { into.Add(goal); return false; }
                if (!Approach(ref at, ref reach, goal.Foot, range, spacing, site, into)) return false;
                into.Add(goal);
                at = goal.Foot;
                reach = range;
            }
            switch (end.Kind)
            {
                case RouteEndKind.Mast:
                    if (!Approach(ref at, ref reach, end.At, range, spacing, site, into)) return false;
                    if (Vector3.Distance(at, end.At) >= spacing) return true;
                    into.Add(new RouteNode { Foot = end.At, Fixed = true, Reason = "place.tooClose" });
                    return false;
                case RouteEndKind.Device:
                    // The last mast hands over itself: there is always one (the start, when the route brings it), and it
                    // stands in reach of the inlet.
                    while (into.Count == 0 && !end.FromStart || end.Distance(at) > end.Range)
                    {
                        float way = Mathf.Max(spacing, Arc(at, end.At) - end.Range * RangeShare);
                        if (!Next(ref at, ref reach, end.At, way, range, spacing, site, into, end)) return false;
                    }
                    return true;
                default:
                    return into.Count > 0 || end.FromStart;
            }
        }

        /// <summary>Masts until the goal is in reach of the last one.</summary>
        private static bool Approach(ref Vector3 at, ref float reach, Vector3 goal, float range, float spacing, RouteSite site, List<RouteNode> into)
        {
            while (Vector3.Distance(at, goal) > reach)
                if (!Next(ref at, ref reach, goal, Arc(at, goal), range, spacing, site, into)) return false;
            return true;
        }

        /// <summary>One more mast on <paramref name="way"/> metres towards the goal.</summary>
        private static bool Next(ref Vector3 at, ref float reach, Vector3 goal, float way, float range, float spacing, RouteSite site,
            List<RouteNode> into, RouteEnd end = default)
        {
            if (into.Count >= MaxNodes - 1) { into.Add(new RouteNode { Foot = goal, Reason = "place.maxMasts" }); return false; }
            bool found = Step(at, goal, way, reach, spacing, site, end, out var node);
            into.Add(node);
            at = node.Foot;
            reach = range;
            return found;
        }

        /// <summary>One mast towards the goal: as far as the beam reaches, else beside the way, else nearer.</summary>
        private static bool Step(Vector3 at, Vector3 goal, float way, float reach, float spacing, RouteSite site, in RouteEnd end, out RouteNode node)
        {
            node = default;
            float left = Arc(at, goal);
            // Equal steps instead of one short rest at the end.
            float even = way / Mathf.Ceil(way / (reach * RangeShare));
            foreach (float share in Shorter)
            {
                float along = Mathf.Max(spacing * 1.05f, even * share);
                foreach (float aside in Aside)
                {
                    var tried = site(Along(at, goal, along, aside));
                    if (tried.Reason == null)
                    {
                        float distance = Vector3.Distance(at, tried.Foot);
                        if (distance > reach) { tried.Reason = "place.tooFar"; tried.Argument = distance; }
                        else if (distance < spacing || Vector3.Distance(tried.Foot, goal) < spacing) tried.Reason = "place.tooClose";
                        // Always nearer to the goal, unless it is reached from here: the way ends for sure.
                        else if ((end.Kind != RouteEndKind.Device || end.Distance(tried.Foot) > end.Range) && Arc(tried.Foot, goal) > left - spacing * .5f) tried.Reason = "place.blocked";
                    }
                    if (tried.Reason == null) { node = tried; return true; }
                    // The first refusal belongs to the straight way: that is the one worth telling.
                    if (node.Reason == null) node = tried;
                }
            }
            return false;
        }

        /// <summary>Metres along the surface between two planet-local points, at the mean of their radii.</summary>
        public static float Arc(Vector3 a, Vector3 b) =>
            Mathf.Atan2(Vector3.Cross(a, b).magnitude, Vector3.Dot(a, b)) * (a.magnitude + b.magnitude) * .5f;

        /// <summary>Point on the great circle from a to b after some metres, stepped aside at right angles to it.</summary>
        public static Vector3 Along(Vector3 a, Vector3 b, float metres, float aside)
        {
            Vector3 up = a.normalized, way = Vector3.ProjectOnPlane(b, up).normalized;
            float radius = a.magnitude, angle = metres / radius;
            Vector3 n = up * Mathf.Cos(angle) + way * Mathf.Sin(angle);
            Vector3 across = Vector3.Cross(n, way).normalized;
            float total = Arc(a, b);
            float height = total > 0 ? Mathf.Lerp(radius, b.magnitude, metres / total) : radius;
            return (n + across * (aside / radius)).normalized * height;
        }
    }
}
