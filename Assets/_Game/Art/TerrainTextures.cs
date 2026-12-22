using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// The one tiling volume texture of the terrain's surface structure (shader <c>Planet Harvest/Earth Terrain</c>),
    /// generated once at runtime like <see cref="WearTextures"/> (Resources holds shaders only). A volume, not a flat
    /// tile: the shader samples it in planet space with a single lookup per scale, without seams on curved ground, and
    /// a freshly dug wall shows the same grain the rock had all along. Its mip levels average the grain away with
    /// distance, so huge areas stay calm instead of shimmering. All channels wrap seamlessly and have a mean of 0.5,
    /// so the structure never shifts the brightness of the ground:
    /// R = fine grain, G = clods and pebbles (rounded cells), B = soft blotches, A = height for the relief.
    /// </summary>
    public static class TerrainTextures
    {
        public const int Size = 64;
        /// <summary>Spread of every channel round 0.5 (standard deviation), the same for all so the shader can mix them.</summary>
        public const float Spread = .17f;
        private static Texture3D detail;

        /// <summary>The shared texture (created on first use; survives scene changes).</summary>
        public static Texture3D Detail
        {
            get
            {
                if (!detail) detail = Build(Size);
                return detail;
            }
        }

        private static float Hash(int x, int y, int z, int period, int seed)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            z = ((z % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1440662683 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
        }

        /// <summary>Periodic value noise: lattice of <paramref name="period"/> cells over the unit cube.</summary>
        public static float Noise(float u, float v, float w, int period, int seed)
        {
            float x = u * period, y = v * period, z = w * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y), z0 = Mathf.FloorToInt(z);
            float fx = x - x0, fy = y - y0, fz = z - z0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            fz = fz * fz * (3 - 2 * fz);
            float a = Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, z0, period, seed), Hash(x0 + 1, y0, z0, period, seed), fx),
                Mathf.Lerp(Hash(x0, y0 + 1, z0, period, seed), Hash(x0 + 1, y0 + 1, z0, period, seed), fx), fy);
            float b = Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, z0 + 1, period, seed), Hash(x0 + 1, y0, z0 + 1, period, seed), fx),
                Mathf.Lerp(Hash(x0, y0 + 1, z0 + 1, period, seed), Hash(x0 + 1, y0 + 1, z0 + 1, period, seed), fx), fy);
            return Mathf.Lerp(a, b, fz);
        }

        /// <summary>Periodic distance to the nearest random point, one per cell (Voronoi F1), in cell units.</summary>
        private static float Cells(float u, float v, float w, int cells, int seed)
        {
            float x = u * cells, y = v * cells, z = w * cells;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y), cz = Mathf.FloorToInt(z);
            float best = 8;
            for (int k = -1; k <= 1; k++)
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                float px = cx + i + Hash(cx + i, cy + j, cz + k, cells, seed) - x;
                float py = cy + j + Hash(cx + i, cy + j, cz + k, cells, seed + 7) - y;
                float pz = cz + k + Hash(cx + i, cy + j, cz + k, cells, seed + 13) - z;
                best = Mathf.Min(best, px * px + py * py + pz * pz);
            }
            return Mathf.Sqrt(best);
        }

        /// <summary>
        /// The texels of a cube of this edge, x fastest, then y, then z. Pure arithmetic (no Unity objects), spread over
        /// all cores; the same input always gives the same texels.
        /// </summary>
        public static Color32[] Compute(int size)
        {
            int slice = size * size, count = slice * size;
            var grain = new float[count];
            var clods = new float[count];
            var soft = new float[count];
            var height = new float[count];
            float step = 1f / size;
            Parallel.For(0, size, k =>
            {
                float w = (k + .5f) * step;
                for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float u = (i + .5f) * step, v = (j + .5f) * step;
                    int index = k * slice + j * size + i;
                    // Fine grain: three close octaves, nothing coarse (that is what the other channels are for).
                    grain[index] = Noise(u, v, w, 12, 11) * .45f + Noise(u, v, w, 21, 23) * .35f + Noise(u, v, w, 32, 37) * .2f;
                    // Clods: rounded lumps, flat in the middle with a dark seam between neighbours.
                    float lump = Mathf.SmoothStep(0, .62f, Cells(u, v, w, 7, 5));
                    clods[index] = 1 - lump * lump;
                    // Soft blotches: broad and smooth.
                    soft[index] = Noise(u, v, w, 3, 41) * .55f + Noise(u, v, w, 6, 43) * .3f + Noise(u, v, w, 11, 47) * .15f;
                    height[index] = clods[index] * .5f + grain[index] * .3f + soft[index] * .2f;
                }
            });
            Normalize(grain);
            Normalize(clods);
            Normalize(soft);
            Normalize(height);
            var pixels = new Color32[count];
            for (int n = 0; n < count; n++)
                pixels[n] = new Color32(Byte(grain[n]), Byte(clods[n]), Byte(soft[n]), Byte(height[n]));
            return pixels;
        }

        /// <summary>Moves a channel to mean 0.5 and the common spread, so no pattern brightens or darkens the ground.</summary>
        private static void Normalize(float[] values)
        {
            double sum = 0, squares = 0;
            foreach (float v in values) { sum += v; squares += (double)v * v; }
            double mean = sum / values.Length;
            double deviation = System.Math.Sqrt(System.Math.Max(squares / values.Length - mean * mean, 1e-12));
            float gain = (float)(Spread / deviation);
            for (int n = 0; n < values.Length; n++)
                values[n] = Mathf.Clamp01(.5f + (values[n] - (float)mean) * gain);
        }

        private static byte Byte(float value) => (byte)Mathf.RoundToInt(value * 255);

        public static Texture3D Build(int size)
        {
            var texture = new Texture3D(size, size, size, GraphicsFormat.R8G8B8A8_UNorm, TextureCreationFlags.MipChain)
            {
                name = "Gelände-Struktur", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(Compute(size));
            texture.Apply(true, true);
            return texture;
        }
    }
}
