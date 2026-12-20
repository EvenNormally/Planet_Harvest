using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// The one tiling texture of the worn metal (shader <c>Planet Harvest/Field Finish Worn</c>), generated once at runtime
    /// like <see cref="WaterTextures"/> (Resources holds shaders only). All channels wrap seamlessly, so the shader samples
    /// it triplanar in object space at two sizes:
    /// R = grunge (large blotches: where paint goes first, dirt, rough and smooth patches),
    /// G = scratches (thin lines in a few main directions, like tool and boot marks),
    /// B = rust pores (clusters of pits),
    /// A = height of fine dents and hammer marks (relief through screen-space derivatives, no extra sample).
    /// </summary>
    public static class WearTextures
    {
        public const int Size = 256;
        private static Texture2D detail;

        /// <summary>The shared texture (created on first use; survives scene changes).</summary>
        public static Texture2D Detail
        {
            get
            {
                if (!detail) detail = Build(Size);
                return detail;
            }
        }

        /// <summary>Periodic value noise: lattice of <paramref name="period"/> cells over the unit square.</summary>
        public static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float a = Hash(x0, y0, period, seed), b = Hash(x0 + 1, y0, period, seed);
            float c = Hash(x0, y0 + 1, period, seed), d = Hash(x0 + 1, y0 + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
        }

        /// <summary>Periodic distance to the nearest of a few random points per cell (Voronoi F1), in cell units.</summary>
        private static float Cells(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float best = 8;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                float px = cx + i + Hash(cx + i, cy + j, cells, seed);
                float py = cy + j + Hash(cx + i, cy + j, cells, seed + 7);
                best = Mathf.Min(best, Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y)));
            }
            return best;
        }

        private static float Fbm(float u, float v, int period, int seed)
        {
            return Noise(u, v, period, seed) * .5f + Noise(u, v, period * 2, seed + 1) * .27f +
                   Noise(u, v, period * 4, seed + 2) * .15f + Noise(u, v, period * 8, seed + 3) * .08f;
        }

        /// <summary>Thin anti-aliased segments with wrap-around: a few main directions, many lengths.</summary>
        private static float[] Scratches(int size)
        {
            var field = new float[size * size];
            var random = new System.Random(4711);
            float[] directions = { .35f, 1.9f, 2.6f, .9f };
            for (int s = 0; s < 260; s++)
            {
                float angle = directions[s % directions.Length] + (float)(random.NextDouble() - .5) * .5f;
                float length = size * (.04f + (float)random.NextDouble() * (s < 40 ? .35f : .12f));
                float strength = .35f + (float)random.NextDouble() * .65f;
                float width = s < 40 ? 1.1f : .7f;
                float x0 = (float)random.NextDouble() * size, y0 = (float)random.NextDouble() * size;
                float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle);
                int steps = Mathf.CeilToInt(length * 2);
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    // Fades in and out along the scratch.
                    float along = Mathf.Sin(t * Mathf.PI);
                    float x = x0 + dx * length * t, y = y0 + dy * length * t;
                    int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
                    for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        float px = ix + ox + .5f, py = iy + oy + .5f;
                        // Distance across the line only.
                        float across = Mathf.Abs((px - x) * dy - (py - y) * dx);
                        float value = Mathf.Clamp01(1 - across / width) * strength * along;
                        int wx = ((ix + ox) % size + size) % size, wy = ((iy + oy) % size + size) % size;
                        int index = wy * size + wx;
                        if (value > field[index]) field[index] = value;
                    }
                }
            }
            return field;
        }

        public static Texture2D Build(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Verschleiß-Detail", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4,
                hideFlags = HideFlags.HideAndDontSave
            };
            var scratches = Scratches(size);
            var pixels = new Color32[size * size];
            float step = 1f / size;
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float u = (i + .5f) * step, v = (j + .5f) * step;
                // Grunge: broad blotches with a ragged edge.
                float grunge = Fbm(u, v, 4, 11);
                grunge = Mathf.Clamp01((grunge - .5f) * 1.9f + .5f);
                // Rust pores: clusters of round pits where a coarse noise allows them.
                float pits = 1 - Mathf.SmoothStep(.05f, .32f, Cells(u, v, 22, 5));
                float cluster = Mathf.SmoothStep(.45f, .75f, Fbm(u, v, 3, 31));
                float rust = Mathf.Clamp01(pits * (.35f + .65f * cluster) + cluster * .25f * Noise(u, v, 40, 17));
                // Height: hammer dents (cells) and fine grain.
                float dents = Mathf.SmoothStep(0, .55f, Cells(u, v, 9, 41));
                float height = Mathf.Clamp01(dents * .55f + Noise(u, v, 48, 53) * .3f + Noise(u, v, 96, 59) * .15f);
                pixels[j * size + i] = new Color32((byte)(grunge * 255), (byte)(scratches[j * size + i] * 255),
                    (byte)(rust * 255), (byte)(height * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
