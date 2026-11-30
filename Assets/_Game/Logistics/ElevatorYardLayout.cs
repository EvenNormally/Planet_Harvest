using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// The container yard: one ring of container slots on the ground around the elevator platform (see
    /// ENTSCHEIDUNGEN.md #40). Pure geometry, no terrain and no scene, so host and guest get identical slots and every
    /// slot is reserved from the start. Measures in metres, angles in degrees around the elevator up axis
    /// (0 = +z = bridge, 90 = +x = intake hopper).
    /// </summary>
    public static class ElevatorYardLayout
    {
        /// <summary>Free walkway between platform edge and the inner container edge.</summary>
        public const float Walkway = 3;
        /// <summary>Free gap between neighbouring containers (at their inner corners).</summary>
        public const float Gap = 1.5f;
        /// <summary>Free lane beside the bridge, the landing dock and in front of the intake.</summary>
        public const float Lane = 4;

        /// <summary>Something the ring must leave a lane for: centre angle and half width of the obstacle itself.</summary>
        public readonly struct Opening
        {
            public readonly float Angle, HalfWidth, Clearance;

            public Opening(float angle, float halfWidth, float clearance = Lane)
            {
                Angle = angle;
                HalfWidth = halfWidth;
                Clearance = clearance;
            }
        }

        public readonly struct Layout
        {
            /// <summary>Radius of the container centres.</summary>
            public readonly float Radius;
            /// <summary>Slot angles in reservation order (nearest to the bridge first, alternating sides).</summary>
            public readonly float[] Angles;

            public Layout(float radius, float[] angles)
            {
                Radius = radius;
                Angles = angles;
            }

            public Vector3 Position(int slot) => Quaternion.Euler(0, Angles[slot], 0) * Vector3.forward * Radius;
        }

        /// <summary>
        /// Smallest ring (starting at platform + walkway + half depth) that holds <paramref name="count"/> containers of
        /// <paramref name="size"/> (x width, y depth) with the gap between neighbours and the lanes around the openings.
        /// Slots spread evenly inside each free arc.
        /// </summary>
        public static Layout Solve(float platformRadius, Vector2 size, int count, IList<Opening> openings,
            Func<float, float, bool> groundOk = null)
        {
            if (count <= 0) return new Layout(platformRadius + Walkway + size.y * .5f, Array.Empty<float>());
            float radius = platformRadius + Walkway + size.y * .5f;
            for (int attempt = 0; attempt < 200; attempt++, radius += .25f)
            {
                var angles = TryRing(radius, size, count, openings, groundOk);
                if (angles != null) return new Layout(radius, angles);
            }
            throw new InvalidOperationException("Containerring passt nicht.");
        }

        /// <summary>
        /// <paramref name="groundOk"/> (angle, radius) rejects container sites on unsuitable ground (too steep, wall,
        /// foundation too tall). It is sampled every degree; a bad sample blocks the angles a container there would cover.
        /// </summary>
        private static float[] TryRing(float radius, Vector2 size, int count, IList<Opening> openings, Func<float, float, bool> groundOk)
        {
            float inner = radius - size.y * .5f;
            // Neighbours: inner corners at least Gap apart.
            float step = 2 * Mathf.Asin(Mathf.Min(1, (size.x + Gap) / (2 * inner))) * Mathf.Rad2Deg;
            float halfAngle = Mathf.Asin(Mathf.Min(1, size.x * .5f / inner)) * Mathf.Rad2Deg;
            // Blocked intervals: container side must keep obstacle half width + clearance from the opening axis.
            var blocked = new List<(float from, float to)>();
            foreach (var opening in openings)
            {
                float offset = opening.HalfWidth + opening.Clearance + size.x * .5f;
                if (offset >= inner) return null;
                float half = Mathf.Asin(offset / inner) * Mathf.Rad2Deg;
                blocked.Add((Mathf.Repeat(opening.Angle - half, 360), Mathf.Repeat(opening.Angle + half, 360)));
            }
            if (groundOk != null)
                for (int degree = 0; degree < 360; degree++)
                    if (!groundOk(degree, radius)) blocked.Add((Mathf.Repeat(degree - halfAngle, 360), Mathf.Repeat(degree + halfAngle, 360)));
            var arcs = FreeArcs(blocked);
            // Container centres keep half a container away from the arc ends.
            var capacity = new int[arcs.Count];
            int total = 0;
            for (int i = 0; i < arcs.Count; i++)
            {
                float usable = arcs[i].length - 2 * halfAngle;
                capacity[i] = usable < 0 ? 0 : 1 + Mathf.FloorToInt(usable / step + 1e-4f);
                total += capacity[i];
            }
            if (total < count) return null;
            // Remove slots where they are densest until exactly count remain (deterministic).
            var used = (int[])capacity.Clone();
            while (total > count)
            {
                int best = -1;
                float bestSpacing = float.MaxValue;
                for (int i = 0; i < arcs.Count; i++)
                {
                    if (used[i] == 0) continue;
                    float spacing = arcs[i].length / used[i];
                    if (spacing < bestSpacing - 1e-4f) { bestSpacing = spacing; best = i; }
                }
                used[best]--;
                total--;
            }
            var angles = new List<float>(count);
            for (int i = 0; i < arcs.Count; i++)
            {
                if (used[i] == 0) continue;
                // Spread from one arc end to the other (centres half a container inside), at least one step apart.
                float usable = arcs[i].length - 2 * halfAngle;
                float spacing = used[i] > 1 ? Mathf.Min(usable / (used[i] - 1), step * 1.6f) : 0;
                float first = arcs[i].start + arcs[i].length * .5f - spacing * (used[i] - 1) * .5f;
                for (int k = 0; k < used[i]; k++) angles.Add(Mathf.Repeat(first + k * spacing, 360));
            }
            // Reservation order: closest to the bridge (0°) first, so the starting containers greet the arriving player.
            angles.Sort((a, b) =>
            {
                float da = Mathf.Abs(Mathf.DeltaAngle(0, a)), db = Mathf.Abs(Mathf.DeltaAngle(0, b));
                return da != db ? da.CompareTo(db) : Mathf.DeltaAngle(0, a).CompareTo(Mathf.DeltaAngle(0, b));
            });
            return angles.ToArray();
        }

        /// <summary>Free arcs between blocked intervals (start angle, length), ordered from 0°.</summary>
        private static List<(float start, float length)> FreeArcs(List<(float from, float to)> blocked)
        {
            var marks = new bool[3600];
            foreach (var (from, to) in blocked)
            {
                int a = Mathf.FloorToInt(from * 10), b = Mathf.CeilToInt(to * 10);
                for (int i = a; ; i = (i + 1) % 3600)
                {
                    marks[i % 3600] = true;
                    if (i % 3600 == b % 3600) break;
                }
            }
            var arcs = new List<(float, float)>();
            int first = Array.IndexOf(marks, true);
            if (first < 0) { arcs.Add((0, 360)); return arcs; }
            int run = 0, start = -1;
            for (int n = 1; n <= 3600; n++)
            {
                int i = (first + n) % 3600;
                if (!marks[i]) { if (start < 0) start = i; run++; }
                if ((marks[i] || n == 3600) && start >= 0)
                {
                    arcs.Add((start / 10f, run / 10f));
                    start = -1;
                    run = 0;
                }
            }
            return arcs;
        }

        /// <summary>True when a local point (relative to the elevator root) lies inside an opening lane (centre ± half width + clearance).</summary>
        public static bool InLane(Vector3 local, Opening opening)
        {
            Vector3 axis = Quaternion.Euler(0, opening.Angle, 0) * Vector3.forward;
            Vector2 p = new Vector2(local.x, local.z), a = new Vector2(axis.x, axis.z);
            if (Vector2.Dot(p, a) < 0) return false;
            float lateral = Mathf.Abs(p.x * a.y - p.y * a.x);
            return lateral < opening.HalfWidth + opening.Clearance;
        }
    }
}
