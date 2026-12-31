using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>The white glyphs of the controls (tinted by the image that shows them).</summary>
    public enum CasingGlyph { ChevronDown, ChevronRight, Back, More, Plus, Minus, Check, Cross }

    /// <summary>
    /// Surfaces of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594, #600): painted metal, rubber, glass, wear. Everything is
    /// computed here from distances and noise the first time it is asked for, like the plates of <see cref="UiKit"/>;
    /// there is no picture file. Sliced sprites hold <see cref="Scale"/> texture pixels per layout pixel. All parts are lit
    /// from the top left, also the four corner buffers, which is why each corner has its own sprite.
    /// </summary>
    public static class CasingArt
    {
        /// <summary>Texture pixels per layout pixel of the sliced sprites (the value for <c>pixelsPerUnitMultiplier</c>).</summary>
        public const float Scale = 2;
        public const int ChipKinds = 6;
        /// <summary>Edge of the wear tile in layout pixels.</summary>
        public const float WearTile = 256;
        private const int WearSize = 512, BumperSize = 132, GlyphSize = 64;

        private static Sprite lacquer, shadow, glass, tile, key, primary, slot, glare, ring, socket, light, glow, knob, line;
        private static Texture2D wear;
        private static readonly Sprite[] bumpers = new Sprite[4], chips = new Sprite[ChipKinds];
        private static readonly Sprite[] glyphs = new Sprite[System.Enum.GetValues(typeof(CasingGlyph)).Length];

        private delegate float Field(float x, float y);
        /// <summary>Colour of a pixel: depth inside the shape in pixels, light from -1 (away) to 1 (towards the top left).</summary>
        private delegate Color Shade(float depth, float lit, float x, float y);

        // ------------------------------------------------------------------ sprites

        /// <summary>The painted plate of a window: dark outline, lit rim, an engraved seam near the edge.</summary>
        public static Sprite Lacquer => lacquer ? lacquer : lacquer = Relief("Gehäuse Lack", 128, 128, 48,
            (x, y) => RoundBox(x, y, 64, 64, 64, 64, 9), (depth, lit, x, y) =>
            {
                Color rim = Color.Lerp(CasingKit.LacquerShade, CasingKit.LacquerEdge, Mathf.SmoothStep(0, 1, lit * .5f + .5f));
                Color colour = Color.Lerp(CasingKit.Outline, rim, Band(depth, 3));
                colour = Color.Lerp(colour, CasingKit.Lacquer, Band(depth, 6.5f));
                // Engraved seam: a dark line with a light one inside it.
                colour = Color.Lerp(colour, CasingKit.LacquerShade, Band(depth, 15) * (1 - Band(depth, 17)) * .85f);
                return Color.Lerp(colour, CasingKit.LacquerEdge, Band(depth, 17) * (1 - Band(depth, 18.5f)) * .3f);
            });

        /// <summary>Soft shadow under a window; the image stands <see cref="ShadowReach"/> beyond the plate on every side.</summary>
        public static Sprite Shadow
        {
            get
            {
                if (shadow) return shadow;
                const int size = 128;
                float reach = ShadowReach * Scale;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = RoundBox(x + .5f, y + .5f, 64, 64, 64 - reach, 64 - reach, 10);
                    float fall = Mathf.Clamp01(1 - d / reach);
                    pixels[y * size + x] = new Color(0, 0, 0, fall * fall * .5f);
                }
                return shadow = Make("Gehäuse Schatten", size, size, pixels, 60);
            }
        }

        /// <summary>How far the shadow image reaches beyond the plate (layout pixels).</summary>
        public const float ShadowReach = 16;

        /// <summary>The dark glass that holds the large graphic: sunk into the plate, cut corners, a lit rim.</summary>
        public static Sprite Glass => glass ? glass : glass = Relief("Gehäuse Glas", 128, 128, 48,
            (x, y) => CutBox(x, y, 64, 64, 64, 64, 22), (depth, lit, x, y) =>
            {
                // Sunk in: the rim towards the light lies in shadow, the one away from it catches the light.
                Color rim = Color.Lerp(new Color32(104, 118, 136, 255), new Color32(44, 52, 64, 255), Mathf.SmoothStep(0, 1, lit * .5f + .5f));
                Color colour = Color.Lerp(new Color32(8, 10, 14, 255), rim, Band(depth, 2.5f));
                float shade = (1 - Mathf.SmoothStep(0, 1, (depth - 5) / 14f)) * Mathf.Clamp01(lit) * .35f;
                Color body = Color.Lerp(CasingKit.Glass, Color.black, shade);
                return Color.Lerp(colour, body, Band(depth, 5));
            });

        /// <summary>Tile on the glass (a key figure, a row of a list): thin line, a little lighter than the glass.</summary>
        public static Sprite Tile => tile ? tile : tile = Relief("Gehäuse Kachel", 96, 96, 36,
            (x, y) => CutBox(x, y, 48, 48, 48, 48, 13), (depth, lit, x, y) =>
                Color.Lerp(CasingKit.GlassLine, CasingKit.GlassTile, Band(depth, 2.2f)));

        /// <summary>Rubber key: buttons and the rows that open a list.</summary>
        public static Sprite Key => key ? key : key = MakeKey("Gehäuse Taste", new Color32(11, 13, 17, 255), new Color32(74, 83, 98, 255),
            new Color32(40, 46, 56, 255), CasingKit.Rubber, new Color32(22, 25, 31, 255));

        /// <summary>The one yellow key of a window: its main action.</summary>
        public static Sprite Primary => primary ? primary : primary = MakeKey("Gehäuse Haupttaste", new Color32(52, 32, 6, 255),
            new Color32(255, 220, 112, 255), new Color32(222, 156, 18, 255), CasingKit.Primary, new Color32(190, 126, 12, 255));

        private static Sprite MakeKey(string name, Color outline, Color rimLight, Color rimDark, Color body, Color lip) =>
            Relief(name, 96, 96, 36, (x, y) => CutBox(x, y, 48, 48, 48, 48, 15), (depth, lit, x, y) =>
            {
                Color rim = Color.Lerp(rimDark, rimLight, Mathf.SmoothStep(0, 1, lit * .5f + .5f));
                Color colour = Color.Lerp(outline, rim, Band(depth, 3));
                // The lower lip: the key stands a little out of the plate.
                Color face = Color.Lerp(lip, body, Mathf.Clamp01((y - 10.5f) * .5f + .5f));
                return Color.Lerp(colour, face, Band(depth, 5.5f));
            });

        /// <summary>Sunken slot: text fields, the track of a slider, the value of a stepper.</summary>
        public static Sprite Slot => slot ? slot : slot = Relief("Gehäuse Mulde", 96, 96, 36,
            (x, y) => CutBox(x, y, 48, 48, 48, 48, 11), (depth, lit, x, y) =>
            {
                Color rim = Color.Lerp(new Color32(70, 79, 94, 255), new Color32(9, 11, 15, 255), Mathf.SmoothStep(0, 1, lit * .5f + .5f));
                float shade = (1 - Mathf.SmoothStep(0, 1, (depth - 3) / 9f)) * Mathf.Clamp01(lit) * .4f;
                return Color.Lerp(rim, Color.Lerp(CasingKit.Slot, Color.black, shade), Band(depth, 3));
            });

        /// <summary>White outline with cut corners (check box, focus frame); tint it.</summary>
        public static Sprite Ring => ring ? ring : ring = Relief("Gehäuse Rahmen", 64, 64, 24,
            (x, y) => CutBox(x, y, 32, 32, 32, 32, 9), (depth, lit, x, y) => new Color(1, 1, 1, 1 - Band(depth, 4)));

        /// <summary>Two light strokes in the upper left corner of a glass.</summary>
        public static Sprite Glare
        {
            get
            {
                if (glare) return glare;
                const int size = 96;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = x + .5f, py = y + .5f;
                    float a = Cover(Segment(px, py, 12, 46, 50, 84) - 2.2f) * .2f;
                    float b = Cover(Segment(px, py, 30, 48, 58, 76) - 1.2f) * .13f;
                    pixels[y * size + x] = new Color(1, 1, 1, Mathf.Max(a, b));
                }
                return glare = Make("Gehäuse Glanz", size, size, pixels, 0);
            }
        }

        /// <summary>Dark socket of a lamp.</summary>
        public static Sprite Socket => socket ? socket : socket = Relief("Gehäuse Fassung", 48, 48, 0,
            (x, y) => Disc(x, y, 24, 24, 23), (depth, lit, x, y) =>
            {
                Color rim = Color.Lerp(new Color32(84, 94, 110, 255), new Color32(20, 23, 29, 255), Mathf.SmoothStep(0, 1, lit * .5f + .5f));
                return Color.Lerp(Color.Lerp(new Color32(8, 9, 12, 255), rim, Band(depth, 2)), new Color32(10, 12, 16, 255), Band(depth, 5));
            });

        /// <summary>The light of a lamp, white with a highlight; tint it.</summary>
        public static Sprite Light => light ? light : light = Relief("Gehäuse Licht", 48, 48, 0,
            (x, y) => Disc(x, y, 24, 24, 17), (depth, lit, x, y) =>
            {
                float spot = Mathf.Clamp01(1 - Mathf.Sqrt((x - 18) * (x - 18) + (y - 30) * (y - 30)) / 9f);
                float value = Mathf.Lerp(.72f, 1, Mathf.Clamp01(depth / 10f));
                return Color.Lerp(new Color(value, value, value, 1), Color.white, spot * .8f);
            });

        /// <summary>Soft halo around a lamp that is on; tint it.</summary>
        public static Sprite Glow
        {
            get
            {
                if (glow) return glow;
                const int size = 64;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fall = Mathf.Clamp01(1 - Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f)) / 32f);
                    pixels[y * size + x] = new Color(1, 1, 1, fall * fall * .55f);
                }
                return glow = Make("Gehäuse Schein", size, size, pixels, 0);
            }
        }

        /// <summary>Round rubber knob of a slider.</summary>
        public static Sprite Knob => knob ? knob : knob = Relief("Gehäuse Knopf", 56, 56, 0,
            (x, y) => Disc(x, y, 28, 28, 27), (depth, lit, x, y) =>
            {
                Color rim = Color.Lerp(new Color32(44, 50, 60, 255), new Color32(112, 124, 142, 255), Mathf.SmoothStep(0, 1, lit * .5f + .5f));
                Color colour = Color.Lerp(new Color32(11, 13, 17, 255), rim, Band(depth, 3));
                Color face = Color.Lerp(new Color32(58, 66, 78, 255), new Color32(74, 84, 100, 255), Mathf.Clamp01(y / 56f));
                return Color.Lerp(colour, face, Band(depth, 6));
            });

        /// <summary>Plain white area (seams, bars); it is only scaled.</summary>
        public static Sprite Line
        {
            get
            {
                if (line) return line;
                var white = Texture2D.whiteTexture;
                line = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                line.name = "Gehäuse Linie";
                return line;
            }
        }

        /// <summary>
        /// Rubber buffer of a window corner with its screw. <paramref name="corner"/>: 0 top left, 1 top right, 2 bottom
        /// left, 3 bottom right.
        /// </summary>
        public static Sprite Bumper(int corner)
        {
            corner = Mathf.Clamp(corner, 0, 3);
            if (bumpers[corner]) return bumpers[corner];
            const float s = BumperSize;
            bool right = (corner & 1) != 0, bottom = (corner & 2) != 0;
            float slot = (17 + corner * 37) * Mathf.Deg2Rad;
            float U(float x) => right ? s - x : x;
            float V(float y) => bottom ? y : s - y;
            return bumpers[corner] = Relief("Gehäuse Puffer " + corner, BumperSize, BumperSize, 0, (x, y) =>
            {
                float u = U(x), v = V(y);
                float d = Mathf.Max(Mathf.Max(-u, -v), Mathf.Max(u - s, v - s));
                d = Mathf.Max(d, (u + v - 1.4f * s) * .70710678f);
                return Mathf.Max(d, (.15f * s - (u + v)) * .70710678f);
            }, (depth, lit, x, y) =>
            {
                float u = U(x), v = V(y);
                Color rim = Color.Lerp(new Color32(24, 27, 33, 255), new Color32(98, 108, 124, 255), Mathf.SmoothStep(0, 1, lit * .5f + .5f));
                Color colour = Color.Lerp(new Color32(9, 10, 13, 255), rim, Band(depth, 3.5f));
                Color body = new Color32(42, 47, 56, 255);
                // Ribs along the inner edge.
                float along = (u + v) / s;
                if (along > .9f && along < 1.36f)
                {
                    float stripe = Mathf.Repeat((along - .9f) / .115f, 1);
                    float groove = Mathf.Clamp01(1 - Mathf.Abs(stripe - .5f) * 5f);
                    body = Color.Lerp(body, new Color32(21, 24, 29, 255), groove * .9f);
                    body = Color.Lerp(body, new Color32(70, 78, 92, 255), Mathf.Clamp01(1 - Mathf.Abs(stripe - .86f) * 9f) * .55f);
                }
                colour = Color.Lerp(colour, body, Band(depth, 8));
                // The screw.
                float sx = right ? s - .36f * s : .36f * s, sy = bottom ? .36f * s : s - .36f * s;
                float away = Mathf.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy)), radius = .15f * s;
                if (away < radius + 1)
                {
                    float light = Mathf.Clamp01(.5f + ((sx - x) + (y - sy)) / (radius * 2.6f));
                    Color head = Color.Lerp(new Color32(74, 80, 92, 255), new Color32(168, 176, 190, 255), light);
                    float dx = x - sx, dy = y - sy;
                    float across = Mathf.Abs(dx * Mathf.Sin(slot) - dy * Mathf.Cos(slot)), other = Mathf.Abs(dx * Mathf.Cos(slot) + dy * Mathf.Sin(slot));
                    float cross = Mathf.Max(Cover(across - 2.2f) * Cover(other - radius * .62f), Cover(other - 2.2f) * Cover(across - radius * .62f));
                    head = Color.Lerp(head, new Color32(18, 20, 25, 255), cross);
                    Color screw = Color.Lerp(new Color32(12, 13, 17, 255), head, Cover(away - (radius - 3.5f)));
                    colour = Color.Lerp(colour, screw, Cover(away - radius));
                }
                return colour;
            });
        }

        /// <summary>
        /// A place where the paint came off at the upper edge of a plate: bare metal with a rim of rust. Turn the image for
        /// the other edges.
        /// </summary>
        public static Sprite Chip(int kind)
        {
            kind = Mathf.Abs(kind) % ChipKinds;
            if (chips[kind]) return chips[kind];
            const int w = 64, h = 32;
            int seed = 131 + kind * 977;
            var pixels = new Color32[w * h];
            float reach = 11 + 13 * Hash(kind, 3, seed), bias = .5f + (Hash(kind, 5, seed) - .5f) * .5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + .5f, below = h - (y + .5f);
                // The height of the patch along the edge: a hill with a ragged outline.
                float t = px / w, hill = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Pow(t, t < bias ? 1.2f : .85f))), .7f);
                float ragged = Noise(px * .13f, 7.3f, seed) * .85f + Noise(px * .3f, below * .3f, seed + 9) * .35f;
                float d = (below - reach * hill * (.25f + ragged)) * .75f;
                float depth = -d;
                Color metal = Color.Lerp(CasingKit.BareMetal, new Color32(112, 116, 118, 255), Noise(px * .32f, below * .9f, seed + 3));
                Color rust = Color.Lerp(CasingKit.Rust, new Color32(96, 46, 24, 255), Noise(px * .5f, below * .5f, seed + 5));
                float rusty = Mathf.Clamp01(1 - (depth - 1.5f) / 4.5f) + Mathf.Clamp01((Noise(px * .3f, below * .3f, seed + 7) - .62f) * 5);
                Color colour = Color.Lerp(metal, rust, Mathf.Clamp01(rusty));
                colour = Color.Lerp(new Color32(58, 20, 16, 255), colour, Band(depth, 1.3f));
                colour.a = Cover(d);
                pixels[y * w + x] = colour;
            }
            return chips[kind] = Make("Gehäuse Abplatzer " + kind, w, h, pixels, 0);
        }

        /// <summary>
        /// Wear that tiles over a plate: fine scratches, a little grime. Mostly transparent; it lies over the paint.
        /// </summary>
        public static Texture2D Wear
        {
            get
            {
                if (wear) return wear;
                const int size = WearSize, period = 8;
                var colours = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * period, v = y / (float)size * period;
                    float cloud = Tiled(u, v, period, 41) * .6f + Tiled(u * 2, v * 2, period * 2, 43) * .28f + Tiled(u * 4, v * 4, period * 4, 47) * .12f;
                    float dark = Mathf.Clamp01((cloud - .54f) * 2f) * .13f, bright = Mathf.Clamp01((.42f - cloud) * 2f) * .028f;
                    colours[y * size + x] = dark > bright ? new Color(0, 0, 0, dark) : new Color(1, .86f, .8f, bright);
                }
                // Scratches: a light line with a dark one under it, as if cut into the paint.
                for (int i = 0; i < 6; i++)
                {
                    float x0 = Hash(i, 1, 59) * size, y0 = Hash(i, 2, 59) * size;
                    float angle = (i % 3 == 2 ? -48 : 26 + Hash(i, 3, 59) * 30) * Mathf.Deg2Rad, length = 18 + Hash(i, 4, 59) * 58;
                    float x1 = x0 + Mathf.Cos(angle) * length, y1 = y0 + Mathf.Sin(angle) * length;
                    float strength = .1f + Hash(i, 5, 59) * .14f;
                    Stroke(colours, size, x0, y0 - 1.4f, x1, y1 - 1.4f, .9f, new Color(0, 0, 0, strength * .8f));
                    Stroke(colours, size, x0, y0, x1, y1, .8f, new Color(1, .84f, .78f, strength));
                }
                for (int i = 0; i < 26; i++)
                {
                    float x0 = Hash(i, 6, 61) * size, y0 = Hash(i, 7, 61) * size;
                    Stroke(colours, size, x0, y0, x0 + .01f, y0, .7f + Hash(i, 8, 61) * 1.1f, new Color(0, 0, 0, .12f + Hash(i, 9, 61) * .16f));
                }
                wear = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Gehäuse Abnutzung", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
                };
                wear.SetPixels(colours);
                wear.Apply(false, true);
                return wear;
            }
        }

        public static Sprite Glyph(CasingGlyph glyph)
        {
            int index = (int)glyph;
            if (glyphs[index]) return glyphs[index];
            const int size = GlyphSize;
            const float half = 4.2f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = x + .5f, py = y + .5f, d;
                switch (glyph)
                {
                    case CasingGlyph.ChevronDown: d = Mathf.Min(Segment(px, py, 14, 40, 32, 22), Segment(px, py, 32, 22, 50, 40)) - half; break;
                    case CasingGlyph.ChevronRight: d = Mathf.Min(Segment(px, py, 24, 50, 42, 32), Segment(px, py, 42, 32, 24, 14)) - half; break;
                    case CasingGlyph.Back:
                        d = Mathf.Min(Segment(px, py, 12, 32, 52, 32), Mathf.Min(Segment(px, py, 12, 32, 28, 48), Segment(px, py, 12, 32, 28, 16))) - half;
                        break;
                    case CasingGlyph.More:
                        d = Mathf.Min(Disc(px, py, 12, 32, 5.5f), Mathf.Min(Disc(px, py, 32, 32, 5.5f), Disc(px, py, 52, 32, 5.5f)));
                        break;
                    case CasingGlyph.Plus: d = Mathf.Min(Segment(px, py, 14, 32, 50, 32), Segment(px, py, 32, 14, 32, 50)) - half; break;
                    case CasingGlyph.Minus: d = Segment(px, py, 14, 32, 50, 32) - half; break;
                    case CasingGlyph.Check: d = Mathf.Min(Segment(px, py, 12, 32, 26, 18), Segment(px, py, 26, 18, 52, 46)) - half; break;
                    default: d = Mathf.Min(Segment(px, py, 16, 16, 48, 48), Segment(px, py, 16, 48, 48, 16)) - half; break;
                }
                pixels[y * size + x] = new Color(1, 1, 1, Cover(d));
            }
            return glyphs[index] = Make("Gehäuse Zeichen " + glyph, size, size, pixels, 0);
        }

        /// <summary>Builds every surface now (the first window would otherwise pay for them) and returns how many there are.</summary>
        public static int Warm()
        {
            int count = 0;
            foreach (var sprite in new[] { Lacquer, Shadow, Glass, Tile, Key, Primary, Slot, Ring, Glare, Socket, Light, Glow, Knob, Line })
                if (sprite) count++;
            for (int i = 0; i < 4; i++) if (Bumper(i)) count++;
            for (int i = 0; i < ChipKinds; i++) if (Chip(i)) count++;
            for (int i = 0; i < glyphs.Length; i++) if (Glyph((CasingGlyph)i)) count++;
            if (Wear) count++;
            return count;
        }

        // ------------------------------------------------------------------ painting

        private static Sprite Relief(string name, int width, int height, int border, Field field, Shade shade)
        {
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float px = x + .5f, py = y + .5f, d = field(px, py);
                if (d > 1) continue;
                // Light from the top left: how far the edge nearest to this pixel faces it.
                float gx = field(px + 1, py) - field(px - 1, py), gy = field(px, py + 1) - field(px, py - 1);
                float length = Mathf.Sqrt(gx * gx + gy * gy);
                float lit = length > 1e-4f ? (-gx + gy) / length * .70710678f : 0;
                Color colour = shade(-d, lit, px, py);
                colour.a *= Cover(d);
                pixels[y * width + x] = colour;
            }
            return Make(name, width, height, pixels, border);
        }

        private static Sprite Make(string name, int width, int height, Color32[] pixels, int border)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = name;
            return sprite;
        }

        /// <summary>Share of a pixel inside a shape whose edge is <paramref name="distance"/> away (negative = inside).</summary>
        private static float Cover(float distance) => Mathf.Clamp01(.5f - distance);

        /// <summary>0 outside a band that starts <paramref name="from"/> pixels inside the shape, 1 inside it.</summary>
        private static float Band(float depth, float from) => Mathf.Clamp01(depth - from + .5f);

        private static float RoundBox(float x, float y, float cx, float cy, float hx, float hy, float radius)
        {
            float qx = Mathf.Abs(x - cx) - (hx - radius), qy = Mathf.Abs(y - cy) - (hy - radius);
            float ox = Mathf.Max(qx, 0), oy = Mathf.Max(qy, 0);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
        }

        /// <summary>Box whose four corners are cut by <paramref name="cut"/> pixels.</summary>
        private static float CutBox(float x, float y, float cx, float cy, float hx, float hy, float cut)
        {
            float ax = Mathf.Abs(x - cx), ay = Mathf.Abs(y - cy);
            return Mathf.Max(Mathf.Max(ax - hx, ay - hy), (ax + ay - (hx + hy - cut)) * .70710678f);
        }

        private static float Disc(float x, float y, float cx, float cy, float radius) =>
            Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - radius;

        private static float Segment(float x, float y, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay, wx = x - ax, wy = y - ay;
            float t = Mathf.Clamp01((wx * vx + wy * vy) / Mathf.Max(1e-5f, vx * vx + vy * vy));
            float dx = wx - vx * t, dy = wy - vy * t;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Draws a line into a tiling picture (it wraps at the edges).</summary>
        private static void Stroke(Color[] colours, int size, float x0, float y0, float x1, float y1, float half, Color ink)
        {
            int minX = Mathf.FloorToInt(Mathf.Min(x0, x1) - half - 1), maxX = Mathf.CeilToInt(Mathf.Max(x0, x1) + half + 1);
            int minY = Mathf.FloorToInt(Mathf.Min(y0, y1) - half - 1), maxY = Mathf.CeilToInt(Mathf.Max(y0, y1) + half + 1);
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float cover = Cover(Segment(x + .5f, y + .5f, x0, y0, x1, y1) - half) * ink.a;
                if (cover <= 0) continue;
                int index = (int)Mathf.Repeat(y, size) * size + (int)Mathf.Repeat(x, size);
                Color under = colours[index];
                float alpha = cover + under.a * (1 - cover);
                Color mixed = alpha > 0 ? (ink * cover + under * (under.a * (1 - cover))) / alpha : ink;
                mixed.a = alpha;
                colours[index] = mixed;
            }
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private static float Noise(float x, float y, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3 - 2 * tx);
            ty = ty * ty * (3 - 2 * ty);
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x0 + 1, y0, seed), tx),
                Mathf.Lerp(Hash(x0, y0 + 1, seed), Hash(x0 + 1, y0 + 1, seed), tx), ty);
        }

        /// <summary>Value noise that repeats after <paramref name="period"/> cells.</summary>
        private static float Tiled(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3 - 2 * tx);
            ty = ty * ty * (3 - 2 * ty);
            int xa = (int)Mathf.Repeat(x0, period), xb = (int)Mathf.Repeat(x0 + 1, period);
            int ya = (int)Mathf.Repeat(y0, period), yb = (int)Mathf.Repeat(y0 + 1, period);
            return Mathf.Lerp(Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), tx), Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), tx), ty);
        }
    }
}
