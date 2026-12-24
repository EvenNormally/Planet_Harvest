using System.Threading.Tasks;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// The surfaces of the orbital station (shader <c>Planet Harvest/Field Finish</c>, keywords _PH_ROOM and _PH_STATION):
    /// one repeating texture array, computed once at runtime like <see cref="WearTextures"/> (no image files). The shader
    /// projects it in object space in metres, so it needs no UVs and travels with moving parts. Tile sizes and strengths of
    /// the layers stand in <c>Art/Shaders/FieldFinish.hlsl</c> (StationLook). Channels:
    /// R = brightness around 0.5 (0.5 = unchanged), G = lines and print (joints, screws, stencils, bus bars, creases),
    /// B = light of a screen, A = height for the relief.
    /// </summary>
    public static class StationTextures
    {
        public const int Size = 512;

        // Order is a contract with StationLayer in FieldFinish.hlsl.
        public const int WallPanel = 0, HullPlate = 1, Floor = 2, Fabric = 3, Solar = 4, Foil = 5, Screen = 6, LayerCount = 7;

        private static readonly int ArrayId = Shader.PropertyToID("_StationTex");
        private static readonly int DetailId = Shader.PropertyToID("_PH_StationDetail");
        private static Texture2DArray surfaces;
        private static bool detail = true;

        /// <summary>The shared array (created on first use; survives scene changes).</summary>
        public static Texture2DArray Surfaces
        {
            get
            {
                if (!surfaces) surfaces = Build(Size);
                return surfaces;
            }
        }

        /// <summary>The surface detail of the station; off shows the plain colours (developer mode).</summary>
        public static bool Detail
        {
            get => detail;
            set
            {
                detail = value;
                Shader.SetGlobalFloat(DetailId, value ? 1 : 0);
            }
        }

        /// <summary>
        /// Gives a material of the plain field finish the array. It shows only with one of the station keywords. Also
        /// pushes the switch: a global is empty after a start or a domain reload.
        /// </summary>
        public static void Apply(Material material)
        {
            if (!material) return;
            material.SetTexture(ArrayId, Surfaces);
            Shader.SetGlobalFloat(DetailId, detail ? 1 : 0);
        }

        public static Texture2DArray Build(int size)
        {
            var array = new Texture2DArray(size, size, LayerCount, TextureFormat.RGBA32, true, true)
            {
                name = "Station-Oberflächen", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8,
                hideFlags = HideFlags.HideAndDontSave
            };
            for (int layer = 0; layer < LayerCount; layer++) array.SetPixels32(Compute(layer, size), layer);
            array.Apply(true, true);
            return array;
        }

        /// <summary>The texels of a layer. Pure arithmetic, spread over all cores; the same input gives the same texels.</summary>
        public static Color32[] Compute(int layer, int size)
        {
            var pixels = new Color32[size * size];
            float step = 1f / size;
            Parallel.For(0, size, j =>
            {
                for (int i = 0; i < size; i++)
                {
                    float u = (i + .5f) * step, v = (j + .5f) * step;
                    Vector4 t = layer switch
                    {
                        WallPanel => WallPanelAt(u, v), HullPlate => HullPlateAt(u, v), Floor => FloorAt(u, v),
                        Fabric => FabricAt(u, v), Solar => SolarAt(u, v), Foil => FoilAt(u, v), _ => ScreenAt(u, v)
                    };
                    pixels[j * size + i] = new Color32(Byte(t.x), Byte(t.y), Byte(t.z), Byte(t.w));
                }
            });
            return pixels;
        }

        private static byte Byte(float value) => (byte)(Mathf.Clamp01(value) * 255 + .5f);

        // ------------------------------------------------------------------------------------------- layers

        /// <summary>
        /// Wall lining, 1.5 m: one tall panel and two square ones beside it, rounded corners, a screw in each corner, a
        /// faint brushed grain and small stencil marks.
        /// </summary>
        private static Vector4 WallPanelAt(float u, float v)
        {
            int panel = u < .5f ? 0 : v < .5f ? 1 : 2;
            float x = u < .5f ? u : u - .5f, y = panel == 2 ? v - .5f : v;
            float h = panel == 0 ? 1 : .5f;
            float inside = Inside(x, y, .5f, h, .016f);      // to the edge of the panel, joint in the middle of the edge
            float joint = 1 - Smooth(.0022f, .0055f, inside);
            float height = .25f + .75f * Smooth(.002f, .011f, inside);

            // Screws, 5 cm from both edges: a dark ring and a slot.
            float sx = Mathf.Min(x, .5f - x) - .034f, sy = Mathf.Min(y, h - y) - .034f;
            float r = Mathf.Sqrt(sx * sx + sy * sy);
            float ring = Band(r, .0065f, .0022f);
            float slot = r < .0055f ? Band(sx + sy, 0, .0018f) : 0;
            height -= .45f * ring + .3f * slot;

            // A stencilled part number low on the tall panel, a small arrow label on one of the square ones.
            float print = 0;
            if (panel == 0) print = Mathf.Max(Lettering(x - .07f, y - .10f, .15f, .018f, 12, 71), Lettering(x - .07f, y - .075f, .09f, .011f, 9, 83));
            else if (panel == 2) print = Mathf.Max(Lettering(x - .30f, y - .40f, .12f, .013f, 10, 97), Box(x - .27f, y - .4065f, .010f, .0065f));

            float grain = Noise(u, v, 6, 160, 11) * .6f + Noise(u, v, 11, 256, 13) * .4f;
            float cloud = Noise(u, v, 3, 3, 17) * .6f + Noise(u, v, 7, 7, 19) * .4f;
            float tone = .6f + (grain - .5f) * .55f + (cloud - .5f) * .6f + (panel - 1) * .10f;
            return new Vector4(tone, Mathf.Max(joint, Mathf.Max(ring * .55f, Mathf.Max(slot * .6f, print * .42f))), 0, height);
        }

        /// <summary>Hull, 2 m: four staggered rows of plates 1 m × 0.5 m, rivets along the seams, faint streaks.</summary>
        private static Vector4 HullPlateAt(float u, float v)
        {
            int row = Mathf.Min((int)(v * 4), 3);
            float shifted = Repeat(u + (row % 2) * .25f);
            int column = Mathf.Min((int)(shifted * 2), 1);
            float x = shifted - column * .5f, y = v - row * .25f;
            float inside = Inside(x, y, .5f, .25f, .006f);
            float seam = 1 - Smooth(.0016f, .0042f, inside);
            float height = .2f + .45f * Smooth(.0015f, .006f, inside);

            // Rivets every 6.25 cm, 3 cm inside the seams.
            const float pitch = 1 / 32f;
            float ex = Mathf.Min(x, .5f - x), ey = Mathf.Min(y, .25f - y);
            float along = Mathf.Abs(Repeat(x / pitch) - .5f) * pitch, up = Mathf.Abs(Repeat(y / pitch) - .5f) * pitch;
            float rivet = 1;
            if (ex > .012f) rivet = Mathf.Min(rivet, Length(along, ey - .0156f));
            if (ey > .012f) rivet = Mathf.Min(rivet, Length(ex - .0156f, up));
            float head = 1 - Smooth(.0022f, .0052f, rivet);
            float rim = Band(rivet, .0056f, .0018f);
            height += .35f * head;

            // Every plate a shade of its own; streaks run up and down the plate and fade out along it.
            float plate = Hash(column, row, 2, 4, 23) - .5f;
            float streak = Noise(u, v, 90, 3, 29) * .6f + Noise(u, v, 200, 5, 31) * .4f;
            float cloud = Noise(u, v, 4, 4, 37) * .6f + Noise(u, v, 9, 9, 41) * .4f;
            float tone = .5f + plate * .55f + (streak - .5f) * .5f * cloud * 1.6f + (cloud - .5f) * .45f;
            float print = row == 1 && column == 0 ? Lettering(x - .33f, y - .06f, .11f, .016f, 9, 59) : 0;
            return new Vector4(tone, Mathf.Max(seam, Mathf.Max(rim * .4f, print * .4f)), 0, height);
        }

        /// <summary>Deck, 1 m: one plate with a raised tread of crossed bars, a flat rim and four bolts.</summary>
        private static Vector4 FloorAt(float u, float v)
        {
            float inside = Inside(u, v, 1, 1, .012f);
            float joint = 1 - Smooth(.003f, .007f, inside);
            const int cells = 20;
            float field = Smooth(.048f, .052f, inside);      // whole cells only: the outer ring stays flat
            float x = u * cells, y = v * cells;
            int cx = (int)x, cy = (int)y;
            float px = x - cx - .5f, py = y - cy - .5f;
            // Bars lie along the two diagonals in turn, like tread plate.
            float a = (px + py) * .7071f, b = (px - py) * .7071f;
            if (((cx + cy) & 1) == 1) (a, b) = (b, a);
            float bar = Length(Mathf.Max(Mathf.Abs(a) - .33f, 0), b);
            float raised = (1 - Smooth(.09f, .17f, bar)) * field;
            float shadow = Band(bar, .20f, .07f) * field;
            float bx = Mathf.Min(u, 1 - u) - .021f, by = Mathf.Min(v, 1 - v) - .021f;
            float bolt = Band(Length(bx, by), .0075f, .0028f);
            float cloud = Noise(u, v, 5, 5, 43) * .6f + Noise(u, v, 60, 60, 47) * .4f;
            float tone = .46f + raised * .28f + (cloud - .5f) * .5f;
            float height = .2f + .25f * Smooth(.003f, .012f, inside) + .5f * raised - .2f * bolt;
            return new Vector4(tone, Mathf.Max(joint, Mathf.Max(shadow * .4f, bolt * .6f)), 0, height);
        }

        /// <summary>Upholstery, 0.5 m: a plain weave, quilted in diamonds with a stitched seam.</summary>
        private static Vector4 FabricAt(float u, float v)
        {
            const int threads = 80;
            float x = u * threads, y = v * threads;
            int cx = (int)x, cy = (int)y;
            float fx = Mathf.Sin((x - cx) * Mathf.PI), fy = Mathf.Sin((y - cy) * Mathf.PI);
            bool over = ((cx + cy) & 1) == 0;
            float weave = over ? fy * (.55f + .45f * fx) : fx * (.55f + .45f * fy);
            // Distance to the two families of diagonal seams, in half diamonds (0 = on the seam, 1 = middle).
            float p = Repeat((u + v) * 2), q = Repeat((u - v) * 2);
            float dp = Mathf.Min(p, 1 - p) * 2, dq = Mathf.Min(q, 1 - q) * 2;
            float cushion = Mathf.Sqrt(Mathf.Clamp01(Mathf.Min(dp, dq)));
            float stitch = Mathf.Max((1 - Smooth(.02f, .05f, dp)) * Smooth(.25f, .4f, Mathf.Abs(Repeat(q * 12) - .5f) * 2),
                (1 - Smooth(.02f, .05f, dq)) * Smooth(.25f, .4f, Mathf.Abs(Repeat(p * 12) - .5f) * 2));
            float yarn = Hash(cx, over ? 0 : cy, threads, threads, 53) - .5f;
            float tone = .32f + weave * .3f + cushion * .1f + yarn * .18f;
            return new Vector4(tone, stitch, 0, .1f + .7f * cushion + .2f * weave);
        }

        /// <summary>Solar cells, 1 m: eight by eight cells with cut corners, fine fingers and three bus bars.</summary>
        private static Vector4 SolarAt(float u, float v)
        {
            const int cells = 8;
            float x = u * cells, y = v * cells;
            int cx = (int)x, cy = (int)y;
            x -= cx; y -= cy;
            float ex = Mathf.Min(x, 1 - x), ey = Mathf.Min(y, 1 - y);
            float edge = Mathf.Min(Mathf.Min(ex, ey), (ex + ey - .11f) * .7071f);
            float cell = Smooth(.015f, .04f, edge);
            float bus = Mathf.Max(Band(x, .2f, .022f), Mathf.Max(Band(x, .5f, .022f), Band(x, .8f, .022f))) * cell;
            float finger = Smooth(.35f, .95f, Mathf.Abs(Repeat(y * 12) - .5f) * 2) * cell;
            float shade = Hash(cx, cy, cells, cells, 61) - .5f;
            float cloud = Noise(u, v, 18, 18, 67) - .5f;
            float tone = .5f + shade * .5f + cloud * .3f;
            float line = Mathf.Max((1 - cell) * .55f, Mathf.Max(bus * .8f, finger * .16f));
            return new Vector4(tone, line, 0, .25f + .55f * cell + .15f * bus);
        }

        /// <summary>Insulation foil, 1.2 m: crumpled facets in two sizes, each with its own shine, and sharp creases.</summary>
        private static Vector4 FoilAt(float u, float v)
        {
            float wu = u + (Noise(u, v, 6, 6, 73) - .5f) * .05f, wv = v + (Noise(u, v, 6, 6, 79) - .5f) * .05f;
            Facet(wu, wv, 8, 89, out float bigTone, out float bigEdge, out float bigSlope);
            Facet(wu, wv, 21, 101, out float smallTone, out float smallEdge, out float smallSlope);
            float crease = Mathf.Max(1 - Smooth(0, .07f, bigEdge), (1 - Smooth(0, .09f, smallEdge)) * .5f);
            float tone = .5f + (bigTone - .5f) * .55f + (smallTone - .5f) * .4f + (bigSlope + smallSlope) * .18f;
            float height = .5f + bigSlope * .3f + smallSlope * .15f + .25f * Mathf.Min(bigEdge, .5f) - .1f * crease;
            return new Vector4(tone, crease * .7f, 0, height);
        }

        /// <summary>Screen, 0.8 m: rows of words, values and bars in two columns; the shader lets them run upwards.</summary>
        private static Vector4 ScreenAt(float u, float v)
        {
            const int rows = 32;
            int column = u < .5f ? 0 : 1, row = Mathf.Min((int)(v * rows), rows - 1);
            float x = (u - column * .5f) * 2, y = v * rows - row;      // 0..1 in the column and in the row
            float kind = Hash(column, row, 2, rows, 103);
            float light = 0;
            float line = Smooth(.24f, .32f, y) * (1 - Smooth(.68f, .76f, y));
            if (x > .06f && x < .94f)
            {
                if (kind < .55f)
                {
                    // Words: runs of glyph-sized cells with gaps, up to the length of the row.
                    const int glyphs = 36;
                    int g = (int)(x * glyphs);
                    float fill = .35f + .6f * Hash(column, row, 2, rows, 107);
                    bool gap = Hash(g / 2, row + column * rows, glyphs, rows * 2, 109) < .24f;
                    if (x < fill && !gap) light = line * (.75f + .25f * Hash(g, row, glyphs, rows, 113)) * Smooth(0, .12f, Repeat(x * glyphs)) * .85f;
                    if (x > .82f && Hash(column, row, 2, rows, 127) > .5f) light = line;       // value at the end of the row
                }
                else if (kind < .85f)
                {
                    // A bar on its dim track.
                    float fill = .2f + .7f * Hash(column, row, 2, rows, 131);
                    light = line * (x < fill ? 1 : .22f);
                }
                else light = Band(y, .5f, .07f) * .4f;       // a rule between two groups
            }
            return new Vector4(.5f, light, light, .5f);
        }

        // ------------------------------------------------------------------------------------------- shapes

        private static float Repeat(float x) => x - Mathf.Floor(x);
        private static float Length(float x, float y) => Mathf.Sqrt(x * x + y * y);

        /// <summary>Smoothstep with the edges first, as in the shader (Mathf.SmoothStep blends values instead).</summary>
        private static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3 - 2 * t);
        }

        /// <summary>A soft line of this half width at <paramref name="at"/>.</summary>
        private static float Band(float x, float at, float half) => 1 - Smooth(half * .4f, half * 1.6f, Mathf.Abs(x - at));

        /// <summary>Distance from a point of a w × h rectangle to its edge with rounded corners (positive inside).</summary>
        private static float Inside(float x, float y, float w, float h, float radius)
        {
            float qx = Mathf.Abs(x - w * .5f) - w * .5f + radius, qy = Mathf.Abs(y - h * .5f) - h * .5f + radius;
            return radius - Mathf.Min(Mathf.Max(qx, qy), 0) - Length(Mathf.Max(qx, 0), Mathf.Max(qy, 0));
        }

        /// <summary>A filled box around the origin.</summary>
        private static float Box(float x, float y, float halfWidth, float halfHeight) =>
            1 - Smooth(-.001f, .001f, Mathf.Max(Mathf.Abs(x) - halfWidth, Mathf.Abs(y) - halfHeight));

        /// <summary>A line of stencil marks (no real letters): cells of a 3 × 5 raster, filled at random, with gaps.</summary>
        private static float Lettering(float x, float y, float width, float height, int letters, int seed)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) return 0;
            float cell = x / width * letters;
            int letter = (int)cell;
            if (Hash(letter, 0, letters, 1, seed) < .15f) return 0;
            float inner = (cell - letter) / .76f;
            if (inner >= 1) return 0;
            int gx = Mathf.Min((int)(inner * 3), 2), gy = Mathf.Min((int)(y / height * 5), 4);
            // The left stem always stands, so a mark reads as a character.
            return gx == 0 || Hash(gx + letter * 3, gy, letters * 3, 5, seed + 1) > .45f ? 1 : 0;
        }

        /// <summary>Voronoi facet: its own shade, the distance to the next crease and its tilt at this point (-1..1).</summary>
        private static void Facet(float u, float v, int cells, int seed, out float shade, out float edge, out float slope)
        {
            float x = u * cells, y = v * cells;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float first = 8, second = 8, dx = 0, dy = 0;
            int nx = 0, ny = 0;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                float px = x - (cx + i + Hash(cx + i, cy + j, cells, cells, seed));
                float py = y - (cy + j + Hash(cx + i, cy + j, cells, cells, seed + 7));
                float d = Length(px, py);
                if (d < first) { second = first; first = d; dx = px; dy = py; nx = cx + i; ny = cy + j; }
                else if (d < second) second = d;
            }
            shade = Hash(nx, ny, cells, cells, seed + 13);
            edge = second - first;
            float angle = Hash(nx, ny, cells, cells, seed + 17) * Mathf.PI * 2;
            slope = Mathf.Clamp(dx * Mathf.Cos(angle) + dy * Mathf.Sin(angle), -1, 1);
        }

        /// <summary>Periodic value noise with its own number of cells along each axis.</summary>
        private static float Noise(float u, float v, int across, int up, int seed)
        {
            float x = u * across, y = v * up;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float a = Hash(x0, y0, across, up, seed), b = Hash(x0 + 1, y0, across, up, seed);
            float c = Hash(x0, y0 + 1, across, up, seed), d = Hash(x0 + 1, y0 + 1, across, up, seed);
            float low = a + (b - a) * fx, high = c + (d - c) * fx;
            return low + (high - low) * fy;
        }

        private static float Hash(int x, int y, int across, int up, int seed)
        {
            x = ((x % across) + across) % across;
            y = ((y % up) + up) % up;
            uint h = unchecked((uint)(x * 374761393 + y * 668265263 + seed * 1274126177));
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }
}
