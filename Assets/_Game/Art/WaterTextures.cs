using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// The one tiling texture of the water shader, generated once at runtime (Resources holds shaders only):
    /// RG = slope of a small ripple height field (0.5 = flat), B = foam breakup, A = caustic light lines. All four
    /// channels wrap seamlessly, so the shader can scroll and scale them freely instead of computing noise per pixel.
    /// </summary>
    public static class WaterTextures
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
        private static float Noise(float u, float v, int period, int seed)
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

        /// <summary>Periodic ripple height: a few octaves of noise plus crossing sine ridges.</summary>
        private static float Ripple(float u, float v)
        {
            float h = Noise(u, v, 6, 11) * .5f + Noise(u, v, 13, 23) * .3f + Noise(u, v, 27, 37) * .2f;
            h += .12f * Mathf.Sin((u * 5 + v * 3) * 2 * Mathf.PI) + .08f * Mathf.Sin((u * -4 + v * 7) * 2 * Mathf.PI);
            return h;
        }

        /// <summary>Periodic Voronoi edge distance: thin bright cell borders like light lines on a pool floor.</summary>
        private static float Caustic(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float f1 = 8, f2 = 8;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                float px = cx + i + .15f + .7f * Hash(cx + i, cy + j, cells, seed);
                float py = cy + j + .15f + .7f * Hash(cx + i, cy + j, cells, seed + 7);
                float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                if (d < f1) { f2 = f1; f1 = d; }
                else if (d < f2) f2 = d;
            }
            return 1 - Mathf.SmoothStep(0, .2f, f2 - f1);
        }

        public static Texture2D Build(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Wasser-Detail", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size * size];
            float step = 1f / size;
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float u = (i + .5f) * step, v = (j + .5f) * step;
                float h = Ripple(u, v);
                float dx = (Ripple(u + step, v) - h) * size * .02f, dy = (Ripple(u, v + step) - h) * size * .02f;
                float foam = Mathf.Clamp01(Noise(u, v, 9, 51) * .6f + Noise(u, v, 31, 67) * .4f);
                float caustic = Mathf.Clamp01(Caustic(u, v, 7, 3) * .7f + Caustic(u, v, 11, 19) * .45f);
                pixels[j * size + i] = new Color32((byte)(Mathf.Clamp01(.5f + dx) * 255), (byte)(Mathf.Clamp01(.5f + dy) * 255),
                    (byte)(foam * 255), (byte)(caustic * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
