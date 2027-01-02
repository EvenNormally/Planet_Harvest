using System.Threading.Tasks;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// The surfaces of the orbital station (shader <c>Planet Harvest/Field Finish Station</c>):
    /// one repeating texture array, computed once at runtime like <see cref="WearTextures"/> (no image files). The shader
    /// projects it in object space in metres, so it needs no UVs and travels with moving parts. Tile sizes and strengths of
    /// the layers stand in <c>Art/Shaders/FieldFinish.hlsl</c> (StationLook). Channels:
    /// R = brightness around 0.5 (0.5 = unchanged), G = lines and print (joints, screws, stencils, bus bars, creases),
    /// B = light of a screen, A = height for the relief.
    /// Drawn for ink lines and dots: few large plates with fine joints; what would flicker stays out.
    /// </summary>
    public static class StationTextures
    {
        public const int Size = 512;

        // Order is a contract with StationLayer in FieldFinish.hlsl.
        public const int WallPanel = 0, HullPlate = 1, Floor = 2, Fabric = 3, Solar = 4, Foil = 5, Screen = 6, Hazard = 7,
            ScreenPlan = 8, ScreenCurves = 9, ScreenDials = 10, Door = 11, LayerCount = 12;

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
        /// Gives a material of the station finish the array. Also pushes the switch: a global is empty after a start or a
        /// domain reload.
        /// </summary>
        public static void Apply(Material material)
        {
            // A player started with -nographics has no texture arrays, but still loads the station.
            if (!material || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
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
                        Fabric => FabricAt(u, v), Solar => SolarAt(u, v), Foil => FoilAt(u, v), Hazard => HazardAt(u, v),
                        ScreenPlan => ScreenPlanAt(u, v), ScreenCurves => ScreenCurvesAt(u, v), ScreenDials => ScreenDialsAt(u, v), Door => DoorAt(u, v),
                        _ => ScreenAt(u, v)
                    };
                    pixels[j * size + i] = new Color32(Byte(t.x), Byte(t.y), Byte(t.z), Byte(t.w));
                }
            });
            return pixels;
        }

        private static byte Byte(float value) => (byte)(Mathf.Clamp01(value) * 255 + .5f);

        // ------------------------------------------------------------------------------------------- layers

        /// <summary>
        /// Wall lining, 3 m: three large panels (one from deck to ceiling, beside it a tall one under a transom), fine joints
        /// and no bolts, one small stencil mark, a few scuffs where hands and boots reach. Calm on purpose: the walls are
        /// large plates, what wears them shows in the paint (StationWear), not in more parts.
        /// </summary>
        private static Vector4 WallPanelAt(float u, float v)
        {
            const float transom = .72f;
            int panel = u < .5f ? 0 : v < transom ? 1 : 2;
            float x = u < .5f ? u : u - .5f, y = panel == 2 ? v - transom : v;
            float h = panel == 0 ? 1 : panel == 1 ? transom : 1 - transom;
            float inside = Inside(x, y, .5f, h, .012f);      // to the edge of the panel, joint in the middle of the edge
            float joint = 1 - Smooth(.0004f, .0020f, inside);
            float height = .35f + .65f * Smooth(.0010f, .0080f, inside);

            // One stencilled part number low on the tall panel, 21 cm wide.
            float print = panel == 0 ? Lettering(x - .06f, y - .045f, .07f, .010f, 9, 71) : 0;

            float cloud = Noise(u, v, 6, 6, 17) * .6f + Noise(u, v, 14, 14, 19) * .4f;
            float brushed = Noise(u, v, 10, 180, 11);
            // Boots up to 30 cm, hands around one metre.
            float reach = Mathf.Max(1 - Smooth(.04f, .12f, v), Band(v, .35f, .09f));
            float scuff = Scuffs(u, v, 28, 151) * Smooth(.50f, .72f, Noise(u, v, 8, 8, 23)) * (.3f + .7f * reach);
            float tone = .58f + (brushed - .5f) * .18f + (cloud - .5f) * .5f + (panel - 1) * .07f;
            return new Vector4(tone, Mathf.Max(joint * .8f, Mathf.Max(print * .35f, scuff * .2f)), 0, height);
        }

        /// <summary>
        /// Leaf of a sliding door, 2.6 m: the tile begins at the foot of the leaf and its middle lies on the pivot, so the drawing knows
        /// where the lock, the fields and the feet are. Two pin stripes, a stencil and flush screws; paint rubbed by hands at the
        /// height of the lock, long hairlines from sliding in the slot, boots at the bottom.
        /// </summary>
        private static Vector4 DoorAt(float u, float v)
        {
            const float tile = 2.6f;
            float x = (u < .5f ? u : u - 1) * tile, y = v * tile, side = Mathf.Abs(x);
            // Pin stripes above and below the band of the lock.
            float stripe = Mathf.Max(Band(y, 1.497f, .0045f), Band(y, .942f, .0045f)) * (1 - Smooth(.30f, .31f, side));
            float print = Lettering(x + .21f, y - 1.322f, .16f, .030f, 6, 91);
            // A screw every 31 cm up both edges of the leaf, on the rim between fields and edge.
            float screw = Length(side - .352f, Repeat((y - .25f) / .3125f + .5f) * .3125f - .15625f);
            float head = 1 - Smooth(.0060f, .0100f, screw), rim = Band(screw, .0115f, .0030f);

            float cloud = Noise(u, v, 5, 5, 61) * .6f + Noise(u, v, 15, 15, 67) * .4f, brushed = Noise(u, v, 9, 200, 71);
            // Hands find the door at the height of the lock: rubbed paint across the whole band.
            float hands = Scuffs(u, v, 36, 73) * (1 - Smooth(.12f, .30f, Mathf.Abs(y - 1.19f)));
            float slide = Smooth(.80f, .92f, Noise(u, v, 3, 340, 79)) * Smooth(.45f, .70f, Noise(u, v, 4, 4, 83));
            float boots = Scuffs(u, v, 30, 157) * (1 - Smooth(.30f, .70f, y)) * Smooth(.40f, .60f, Noise(u, v, 7, 7, 89));
            float tone = .56f + (brushed - .5f) * .16f + (cloud - .5f) * .5f - .10f * (1 - Smooth(.05f, .40f, y));
            float lines = Mathf.Max(Mathf.Max(stripe * .55f, print * .6f), Mathf.Max(rim * .5f, Mathf.Max(hands * .3f, Mathf.Max(slide * .20f, boots * .3f))));
            return new Vector4(tone, lines, 0, .6f + .3f * head - .5f * rim);
        }

        /// <summary>Hull, 2 m: two staggered rows of plates 2 m × 1 m, fine seams, one large rivet in each corner, streaks.</summary>
        private static Vector4 HullPlateAt(float u, float v)
        {
            int row = Mathf.Min((int)(v * 2), 1);
            float x = Repeat(u + row * .5f), y = v - row * .5f;
            float inside = Inside(x, y, 1, .5f, .010f);
            float seam = 1 - Smooth(.0018f, .0046f, inside);
            float height = .15f + .5f * Smooth(.003f, .010f, inside);

            // Four rivets to a plate, 6 cm inside its corners, 2 cm wide.
            float rivet = Length(Mathf.Min(x, 1 - x) - .030f, Mathf.Min(y, .5f - y) - .030f);
            float head = 1 - Smooth(.0035f, .0060f, rivet);
            float rim = Band(rivet, .0068f, .0020f);
            height += .4f * head;

            // The two rows differ by a shade; streaks run up and down the plate and fade out along it.
            float plate = row - .5f;
            float streak = Noise(u, v, 60, 3, 29) * .6f + Noise(u, v, 130, 5, 31) * .4f;
            float cloud = Noise(u, v, 4, 4, 37) * .6f + Noise(u, v, 9, 9, 41) * .4f;
            float tone = .5f + plate * .18f + (streak - .5f) * .5f * cloud * 1.6f + (cloud - .5f) * .45f;
            float print = row == 1 ? Lettering(x - .62f, y - .07f, .15f, .026f, 8, 59) : 0;
            return new Vector4(tone, Mathf.Max(seam, Mathf.Max(rim * .7f, print * .4f)), 0, height);
        }

        /// <summary>Deck, 1 m: one plate with a raised tread of crossed bars, a flat rim, four large bolts and scuffs.</summary>
        private static Vector4 FloorAt(float u, float v)
        {
            float inside = Inside(u, v, 1, 1, .012f);
            float joint = 1 - Smooth(.0065f, .0115f, inside);
            const int cells = 16;
            float field = Smooth(.060f, .0635f, inside);     // whole cells only: the outer ring stays flat
            float x = u * cells, y = v * cells;
            int cx = (int)x, cy = (int)y;
            float px = x - cx - .5f, py = y - cy - .5f;
            // Bars lie along the two diagonals in turn, like tread plate.
            float a = (px + py) * .7071f, b = (px - py) * .7071f;
            if (((cx + cy) & 1) == 1) (a, b) = (b, a);
            float bar = Length(Mathf.Max(Mathf.Abs(a) - .33f, 0), b);
            float raised = (1 - Smooth(.09f, .17f, bar)) * field;
            float shadow = Band(bar, .20f, .07f) * field;
            float bx = Mathf.Min(u, 1 - u) - .034f, by = Mathf.Min(v, 1 - v) - .034f;
            float bolt = Band(Length(bx, by), .0135f, .0034f);
            float scuff = Scuffs(u, v, 9, 157) * Smooth(.45f, .7f, Noise(u, v, 3, 3, 163));
            float cloud = Noise(u, v, 5, 5, 43) * .6f + Noise(u, v, 60, 60, 47) * .4f;
            float tone = .46f + raised * .28f + (cloud - .5f) * .5f;
            float height = .2f + .25f * Smooth(.003f, .012f, inside) + .5f * raised - .2f * bolt;
            return new Vector4(tone, Mathf.Max(joint, Mathf.Max(shadow * .45f, Mathf.Max(bolt * .8f, scuff * .30f))), 0, height);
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

        /// <summary>Hazard stripes, 0.6 m: four black bars at 45 degrees, their paint rubbed thin in places.</summary>
        private static Vector4 HazardAt(float u, float v)
        {
            float across = Mathf.Abs(Repeat((u + v) * 4) - .5f) * 2;       // 0 in the middle of a yellow bar, 1 of a black one
            float bar = Smooth(.47f, .53f, across);
            float rubbed = Smooth(.64f, .86f, Noise(u, v, 11, 11, 137) * .6f + Noise(u, v, 34, 34, 139) * .4f);
            float cloud = Noise(u, v, 5, 5, 149) - .5f;
            return new Vector4(.5f + cloud * .6f, bar * (1 - .55f * rubbed), 0, .5f + .1f * bar);
        }

        /// <summary>Screen, 0.5 m: a plan of the station with its rooms, a grid, a marked place and lines of text beside it.</summary>
        private static Vector4 ScreenPlanAt(float u, float v)
        {
            float grid = Mathf.Max(Band(Repeat(u * 10), .5f, .03f), Band(Repeat(v * 10), .5f, .03f)) * .16f;
            float x = u - .5f, y = v - .52f;
            // Rooms round the arrival node, joined by tunnels: outlines only.
            float light = Outline(x, y, .062f, .062f);
            light = Mathf.Max(light, Outline(x, y - .225f, .054f, .125f));
            light = Mathf.Max(light, Outline(x, y + .175f, .054f, .075f));
            light = Mathf.Max(light, Outline(x + .235f, y, .135f, .082f));
            light = Mathf.Max(light, Outline(x - .225f, y, .125f, .054f));
            light = Mathf.Max(light, Mathf.Max(Box(x, Mathf.Abs(y) - .081f, .012f, .019f), Box(Mathf.Abs(x) - .081f, y, .019f, .012f)) * .7f);
            float place = Length(x + .235f, y);
            light = Mathf.Max(light, Mathf.Max(1 - Smooth(.014f, .020f, place), Band(place, .040f, .004f)));
            light = Mathf.Max(light, Mathf.Max(Lettering(u - .06f, v - .90f, .34f, .036f, 13, 167), Lettering(u - .06f, v - .06f, .22f, .026f, 11, 173)));
            light = Mathf.Max(light, Mathf.Max(Lettering(u - .70f, v - .06f, .24f, .026f, 11, 179), Lettering(u - .70f, v - .11f, .16f, .026f, 8, 181)));
            light = Mathf.Max(light, grid);
            return new Vector4(.5f, light, light, .5f);
        }

        /// <summary>Screen, 0.5 m: three curves over a scale, their readings beside them, a row of bars at the foot.</summary>
        private static Vector4 ScreenCurvesAt(float u, float v)
        {
            float light = 0;
            const float turn = Mathf.PI * 2;
            for (int i = 0; i < 3; i++)
            {
                float foot = .36f + i * .20f, y = v - foot;
                if (y < -.02f || y > .17f) continue;
                // Whole waves only, so the curve meets itself where the tile repeats.
                float wave = .075f + .030f * Mathf.Sin(turn * (u * (2 + i) + i * .3f)) + .020f * Mathf.Sin(turn * (u * (5 + 2 * i) + .2f)) + (Noise(u, 0, 40, 1, 191 + i) - .5f) * .030f;
                light = Mathf.Max(light, Band(y, 0, .0022f) * .45f);
                if (u < .72f)
                {
                    light = Mathf.Max(light, Band(y, wave, .0048f));
                    if (y > 0 && y < wave) light = Mathf.Max(light, .16f);
                }
                else light = Mathf.Max(light, Mathf.Max(Lettering(u - .76f, y - .075f, .18f, .045f, 4, 197 + i), Lettering(u - .76f, y - .035f, .12f, .022f, 6, 211 + i) * .7f));
            }
            // Bars.
            if (v > .06f && v < .28f)
            {
                float x = u * 24;
                int bar = (int)x;
                float top = .06f + .20f * (.25f + .75f * Hash(bar, 0, 24, 1, 223));
                if (Repeat(x) > .22f && v < top) light = Mathf.Max(light, .75f);
            }
            return new Vector4(.5f, light, light, .5f);
        }

        /// <summary>Screen, 0.5 m: four dials with a scale, a lit arc and a needle, a reading under each.</summary>
        private static Vector4 ScreenDialsAt(float u, float v)
        {
            int column = u < .5f ? 0 : 1, row = v < .5f ? 0 : 1, dial = row * 2 + column;
            float x = (u - column * .5f - .25f), y = (v - row * .5f - .28f);
            float r = Length(x, y);
            // 0 at the lower left, 1 at the lower right, clockwise over the top.
            float at = Repeat(.75f - Mathf.Atan2(y, x) / (Mathf.PI * 2));
            at = (at - .125f) / .75f;
            float level = .25f + .6f * Hash(dial, 0, 4, 1, 227);
            float light = 0;
            if (at >= 0 && at <= 1)
            {
                light = Band(r, .150f, .010f) * (at < level ? 1 : .25f);
                float tick = Mathf.Abs(Repeat(at * 10 + .5f) - .5f);
                if (r > .115f && r < .132f && tick < .06f) light = Mathf.Max(light, .8f);
            }
            float angle = (.75f - (level * .75f + .125f)) * Mathf.PI * 2, nx = Mathf.Cos(angle), ny = Mathf.Sin(angle);
            float forward = x * nx + y * ny, aside = Mathf.Abs(x * ny - y * nx);
            if (forward > 0 && forward < .105f) light = Mathf.Max(light, 1 - Smooth(.003f, .007f, aside));
            light = Mathf.Max(light, 1 - Smooth(.012f, .017f, r));
            light = Mathf.Max(light, Lettering(x + .07f, y + .205f, .14f, .038f, 4, 229 + dial));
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

        /// <summary>The outline of a box around the origin.</summary>
        private static float Outline(float x, float y, float halfWidth, float halfHeight) =>
            Band(Mathf.Max(Mathf.Abs(x) - halfWidth, Mathf.Abs(y) - halfHeight), 0, .0050f);

        /// <summary>Short scuffs in all directions, one in some of the cells of a raster; they stay inside their cell.</summary>
        private static float Scuffs(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int cx = (int)x, cy = (int)y;
            if (Hash(cx, cy, cells, cells, seed) < .70f) return 0;
            float angle = Hash(cx, cy, cells, cells, seed + 1) * Mathf.PI, c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            float px = x - cx - .5f, py = y - cy - .5f;
            float along = Mathf.Abs(px * c + py * s), aside = Mathf.Abs(py * c - px * s + along * along * .3f);
            return (1 - Smooth(.18f, .42f, along)) * (1 - Smooth(.015f, .05f, aside));
        }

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
