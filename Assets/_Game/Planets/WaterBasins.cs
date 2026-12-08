using System;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Volume-to-level curves of the water bodies of a field (hypsometry). A body's nominal volume is spread over its
    /// real basin shape: the level sinks slowly while the wide shallows still hold water and faster towards the bed.
    /// Built once from the original ground (the same samples as <see cref="WaterSurfaces"/>), so it never depends on
    /// mining and is identical for host and guest. Procedural fields use a bowl (level ∝ √fill).
    /// </summary>
    public sealed class WaterBasins
    {
        /// <summary>Points of every curve, bed to full level.</summary>
        public const int Samples = 65;
        private const int Bins = 256;

        private readonly float[] top, bed;
        // share[body][k] = share of the volume below level k (0 at the bed, 1 at the full level), strictly increasing.
        private readonly float[][] share;

        public int Count => top.Length;
        /// <summary>Full water line of a body (radius from the centre).</summary>
        public float Top(int body) => top[body];
        /// <summary>Deepest point of a body (radius from the centre).</summary>
        public float Bed(int body) => bed[body];

        public WaterBasins(EarthPlanetField field)
        {
            if (field == null) throw new ArgumentNullException(nameof(field));
            int count = field.Lakes.Count;
            top = new float[count];
            bed = new float[count];
            share = new float[count][];
            for (int l = 0; l < count; l++)
            {
                top[l] = field.LevelOf(l);
                bed[l] = top[l] - Mathf.Max(.5f, field.Lakes[l].Depth);
            }
            if (field.Baked == null)
            {
                for (int l = 0; l < count; l++)
                {
                    bed[l] = Mathf.Min(top[l] - .5f, field.SurfaceRadius(field.Lakes[l].Direction));
                    share[l] = Bowl();
                }
                return;
            }
            // One pass over the water map: a fine histogram of ground heights per body (unweighted samples; the
            // cube-map cells differ in area by a factor below two, which a play curve does not need).
            var world = field.Baked;
            int n = world.FaceSize;
            var low = new float[count];
            var histogram = new double[count][];
            for (int l = 0; l < count; l++)
            {
                low[l] = bed[l] - 4;
                histogram[l] = new double[Bins];
            }
            for (int face = 0; face < 6; face++)
            for (int j = 0; j < n; j += WaterSurfaces.Step)
            for (int i = 0; i < n; i += WaterSurfaces.Step)
            {
                Vector3 d = BakedWorld.SampleDirection(face, i, j, n);
                int body = field.WaterBodyAt(d);
                if (body < 0) continue;
                float ground = field.SurfaceRadius(d);
                if (ground >= top[body]) continue;
                int bin = Mathf.Clamp((int)((ground - low[body]) / (top[body] - low[body]) * Bins), 0, Bins - 1);
                histogram[body][bin]++;
            }
            for (int l = 0; l < count; l++)
            {
                int first = Array.FindIndex(histogram[l], v => v > 0);
                if (first < 0) { share[l] = Bowl(); continue; }
                float width = (top[l] - low[l]) / Bins;
                bed[l] = low[l] + first * width;
                share[l] = Curve(histogram[l], low[l], width, bed[l], top[l]);
            }
        }

        private static float[] Bowl()
        {
            var curve = new float[Samples];
            for (int k = 0; k < Samples; k++)
            {
                float h = k / (float)(Samples - 1);
                curve[k] = h * h;
            }
            return curve;
        }

        /// <summary>Volume below each of the <see cref="Samples"/> levels: V(L) = Σ max(0, L − ground), normalised.</summary>
        private static float[] Curve(double[] histogram, float low, float width, float bed, float top)
        {
            var volume = new double[Samples];
            for (int k = 0; k < Samples; k++)
            {
                double level = bed + (top - bed) * (k / (double)(Samples - 1));
                double sum = 0;
                for (int b = 0; b < histogram.Length; b++)
                {
                    if (histogram[b] <= 0) continue;
                    double ground = low + (b + .5) * width;
                    if (ground < level) sum += histogram[b] * (level - ground);
                }
                volume[k] = sum;
            }
            var curve = new float[Samples];
            double full = volume[Samples - 1];
            if (!(full > 0)) return Bowl();
            for (int k = 0; k < Samples; k++)
            {
                curve[k] = (float)(volume[k] / full);
                // Strictly increasing, so the inverse is well defined even over a flat bed.
                if (k > 0 && curve[k] <= curve[k - 1]) curve[k] = curve[k - 1] + 1e-6f;
            }
            curve[0] = 0;
            curve[Samples - 1] = Mathf.Max(curve[Samples - 1], 1);
            return curve;
        }

        /// <summary>Water line (radius from the centre) of a body for a fill of 0..1.</summary>
        public float Level(int body, float fill)
        {
            var curve = share[body];
            if (!(fill > 0)) return bed[body];
            if (fill >= 1) return top[body];
            int lo = 0, hi = Samples - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (curve[mid] <= fill) lo = mid; else hi = mid;
            }
            float t = (fill - curve[lo]) / Mathf.Max(1e-9f, curve[hi] - curve[lo]);
            return bed[body] + (top[body] - bed[body]) * ((lo + Mathf.Clamp01(t)) / (Samples - 1));
        }

        /// <summary>Fill (0..1) at which a body's water line stands at <paramref name="level"/> (inverse of <see cref="Level"/>).</summary>
        public float FillAt(int body, float level)
        {
            var curve = share[body];
            float h = (level - bed[body]) / (top[body] - bed[body]) * (Samples - 1);
            if (!(h > 0)) return 0;
            if (h >= Samples - 1) return 1;
            int lo = (int)h;
            return Mathf.Clamp01(Mathf.Lerp(curve[lo], curve[lo + 1], h - lo));
        }
    }
}
