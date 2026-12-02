using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Measurements of a baked world on the sphere (acceptance, tests and the bake report): water share per body,
    /// longest water stretch of a lake (graph diameter over wet samples), route length and the closest water to the route.
    /// All values are computed from the shipped data, not from the generator.
    /// </summary>
    public static class CoastWorldSurvey
    {
        /// <summary>Share of the sphere (0..1) covered by each water body of <see cref="EarthPlanetField.Lakes"/>.</summary>
        public static float[] WaterShare(EarthPlanetField field, int samples = 200000)
        {
            var wet = new int[field.Lakes.Count];
            for (int i = 0; i < samples; i++)
            {
                Vector3 n = Fibonacci(i, samples);
                int body = field.WaterBodyAt(n);
                if (body >= 0 && field.SurfaceRadius(n) < field.LevelOf(body)) wet[body]++;
            }
            var share = new float[wet.Length];
            for (int i = 0; i < wet.Length; i++) share[i] = wet[i] / (float)samples;
            return share;
        }

        public static Vector3 Fibonacci(int i, int samples)
        {
            float y = 1 - 2 * (i + .5f) / samples, ring = Mathf.Sqrt(Mathf.Max(0, 1 - y * y)), angle = i * 2.399963f;
            return new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle));
        }

        /// <summary>
        /// Longest water stretch of a body in metres: the diameter of the wet surface samples connected through water
        /// (double sweep of a shortest-path search on the cube-map grid, distances measured on the water surface).
        /// </summary>
        public static float LongestStretch(EarthPlanetField field, int lake, out Vector3 from, out Vector3 to)
        {
            var world = field.Baked;
            int n = world.FaceSize;
            float level = field.LevelOf(lake);
            var wet = new Dictionary<int, Vector3>();
            for (int face = 0; face < 6; face++)
            for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                Vector3 d = BakedWorld.SampleDirection(face, i, j, n);
                if (field.WaterBodyAt(d) != lake || field.SurfaceRadius(d) >= level) continue;
                wet[Key(d)] = d;
            }
            from = to = Vector3.zero;
            if (wet.Count == 0) return 0;
            Vector3 start = default;
            foreach (var d in wet.Values) { start = d; break; }
            Sweep(wet, start, level, n, out var far, out _);
            Sweep(wet, far, level, n, out var other, out float length);
            from = far;
            to = other;
            return length;
        }

        // Directions are keyed on a fine lattice so neighbours from different faces meet.
        private static int Key(Vector3 d)
        {
            Vector3Int q = Vector3Int.RoundToInt(d * 4000);
            unchecked { return (q.x * 73856093) ^ (q.y * 19349663) ^ (q.z * 83492791); }
        }

        private static void Sweep(Dictionary<int, Vector3> wet, Vector3 start, float level, int faceSize, out Vector3 farthest, out float distance)
        {
            // Dijkstra over wet samples; neighbours are wet samples within 1.6 sample spacings.
            var points = new List<Vector3>(wet.Values);
            float spacing = Mathf.PI / 2 / faceSize * 1.6f;
            var grid = new Dictionary<Vector3Int, List<int>>();
            float cell = spacing;
            for (int i = 0; i < points.Count; i++)
            {
                var k = Vector3Int.FloorToInt(points[i] / cell);
                if (!grid.TryGetValue(k, out var list)) grid[k] = list = new List<int>();
                list.Add(i);
            }
            var dist = new float[points.Count];
            for (int i = 0; i < dist.Length; i++) dist[i] = float.MaxValue;
            int s = points.IndexOf(start);
            dist[s] = 0;
            var heap = new SortedSet<(float d, int i)>();
            heap.Add((0, s));
            while (heap.Count > 0)
            {
                var (d, i) = heap.Min;
                heap.Remove(heap.Min);
                if (d > dist[i]) continue;
                var k = Vector3Int.FloorToInt(points[i] / cell);
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    if (!grid.TryGetValue(k + new Vector3Int(x, y, z), out var list)) continue;
                    foreach (int j in list)
                    {
                        float angle = Vector3.Angle(points[i], points[j]) * Mathf.Deg2Rad;
                        if (j == i || angle > spacing) continue;
                        float nd = d + angle * level;
                        if (nd >= dist[j]) continue;
                        if (dist[j] < float.MaxValue) heap.Remove((dist[j], j));
                        dist[j] = nd;
                        heap.Add((nd, j));
                    }
                }
            }
            int best = s;
            for (int i = 0; i < dist.Length; i++) if (dist[i] < float.MaxValue && dist[i] > dist[best]) best = i;
            farthest = points[best];
            distance = dist[best];
        }

        /// <summary>Length of the baked route on the ground (metres) and the largest climb between two waypoints.</summary>
        public static float RouteLength(EarthPlanetField field, out float steepest)
        {
            var route = field.Baked.Route;
            float length = 0;
            steepest = 0;
            for (int i = 0; i < route.Count; i++)
            {
                Vector3 a = route[i], b = route[(i + 1) % route.Count];
                // Ground distance in 1-m steps so slopes count.
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Angle(a, b) * Mathf.Deg2Rad * field.Radius));
                Vector3 previous = a * field.SurfaceRadius(a);
                for (int s = 1; s <= steps; s++)
                {
                    Vector3 d = Vector3.Slerp(a, b, s / (float)steps).normalized;
                    Vector3 p = d * field.SurfaceRadius(d);
                    float rise = Mathf.Abs(p.magnitude - previous.magnitude), run = (p - previous).magnitude;
                    if (run > 1e-3f) steepest = Mathf.Max(steepest, Mathf.Asin(Mathf.Clamp01(rise / run)) * Mathf.Rad2Deg);
                    length += run;
                    previous = p;
                }
            }
            return length;
        }

        /// <summary>Closest wet direction to the route (metres along the surface), sampling the route every metre.</summary>
        public static float RouteDryMargin(EarthPlanetField field)
        {
            var route = field.Baked.Route;
            float best = float.MaxValue;
            for (int i = 0; i < route.Count; i++)
            {
                Vector3 a = route[i];
                // Probe a fan of directions round each waypoint up to 60 m.
                Vector3 t = Vector3.Cross(a, Vector3.up).sqrMagnitude > 1e-4f ? Vector3.Cross(a, Vector3.up).normalized : Vector3.right;
                for (int k = 0; k < 16; k++)
                {
                    Vector3 dir = Quaternion.AngleAxis(k * 22.5f, a) * t;
                    for (float m = 0; m <= 60 && m < best; m += 2)
                    {
                        Vector3 d = (a + dir * (m / field.Radius)).normalized;
                        int body = field.WaterBodyAt(d);
                        if (body >= 0 && field.SurfaceRadius(d) < field.LevelOf(body)) { best = Mathf.Min(best, m); break; }
                    }
                }
            }
            return best;
        }
    }
}
