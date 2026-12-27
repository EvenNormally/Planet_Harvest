using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The symbols of the interface. Things (tools, vehicles, robots, the build plan, dynamite, drone, teleporter) are
    /// drawn from a silhouette of their model (<see cref="IconLibrary.Glyph"/>, baked by Editor/IconBaker, #482); the flat
    /// shape of the same name only stands in when nothing was baked. States, actions and mouse buttons are flat shapes.
    /// The values are not stored anywhere; new ones go at the end because the ranges below are read in order.
    /// </summary>
    public enum Icon
    {
        Credits, Gem, Drill, Laser, Glove, Trunk, Plasma, Rotor, Radius, Speed, Backpack, Bike, Hauler, Machine, Teleport, Lock, Star, Dynamite,
        // Alien tools and vehicles
        Fork, Lash, Grapple, Splitter, Swarm, Singularity, Collector, Crawler, Leviathan,
        // States of the logistics mode (#301): read without the colour.
        StateTick, StateTriangle, StateHourglass, StateCross, StateDrop, StateQuestion, StateRing,
        // Action glyphs of the key list and the device window (flat, one colour): what a key does, read without the text.
        ActOpen, ActLoad, ActUnload, ActMove, ActLink, ActUpgrade, ActPower, ActMount, ActRotate, ActScan, ActBuild, ActMine,
        ActList, ActThrow, ActWalk, ActJump, ActFlow,
        // Mouse glyphs: the pressed part is cut out of the body.
        MouseLeft, MouseRight, MouseWheel,
        // Things that used to share the post on a base (#483): robot, the build plan (sheet with pen), a building, a
        // measure, the two heavy vehicles, the transport drone and the figure of the player.
        Robot, Blueprint, Building, Measure, Borer, Excavator, Drone, Figure,
        // Fun and furniture (#543 ff.): a seat (also the furnishing tab), the emote wheel and its fields.
        Seat, Emote, Hand, HighFive, Clap, Note, Cheer, Shrug, Point
    }

    /// <summary>
    /// Generates the UI icons at runtime: dark outline, flat fill, one highlight. Things come from the baked silhouette
    /// of their model, tinted in the asked colour and shaded like the model; everything else from simple shapes (signed
    /// distances) in one stroke width. One 96 px sprite per icon and colour, cached for the session.
    /// </summary>
    public static class IconKit
    {
        /// <summary>Edge of the generated sprites and of the baked silhouettes (Editor/IconBaker writes the same size).</summary>
        public const int Size = 96;
        /// <summary>Half width of the strokes of the flat symbols, in the unit square of the shapes (#484).</summary>
        private const float Line = .11f;
        private static readonly Dictionary<(Icon, Color32), Sprite> Cache = new Dictionary<(Icon, Color32), Sprite>();
        private static readonly Color Outline = (Color)UiKit.InkLine;

        /// <summary>Forgets the generated sprites (a new icon library, tests).</summary>
        public static void Clear() => Cache.Clear();

        public static Color32 MaterialColor(MaterialId material) => material switch
        {
            MaterialId.Soil => new Color32(222, 140, 80, 255), MaterialId.Stone => new Color32(150, 160, 210, 255),
            MaterialId.IronOre => new Color32(255, 158, 36, 255), MaterialId.CopperOre => new Color32(51, 219, 224, 255),
            MaterialId.Quartz => new Color32(236, 220, 255, 255), MaterialId.Crystal => new Color32(247, 107, 219, 255),
            MaterialId.Water => new Color32(90, 180, 255, 255), MaterialId.Biomass => new Color32(120, 210, 90, 255),
            MaterialId.Gold => new Color32(255, 205, 60, 255), MaterialId.Titanium => new Color32(205, 220, 245, 255),
            MaterialId.AlienAlloy => new Color32(110, 255, 205, 255), MaterialId.CoreMaterial => new Color32(255, 115, 30, 255),
            _ => new Color32(200, 200, 200, 255)
        };

        public static Sprite Get(Icon icon) => Get(icon, Default(icon));

        public static Sprite Get(Icon icon, Color32 fill)
        {
            if (Cache.TryGetValue((icon, fill), out var sprite) && sprite) return sprite;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Icon " + icon, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Size * Size];
            Color body = fill;
            Color light = Color.Lerp(body, Color.white, .55f);
            if (FromModel(icon, body, light, pixels)) { }
            else
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // p in [-1, 1], y up.
                Vector2 p = new Vector2((x + .5f) / Size * 2 - 1, (y + .5f) / Size * 2 - 1);
                float d = Shape(icon, p);
                float px = 2f / Size;
                float inside = Mathf.Clamp01(.5f - d / px);
                float rim = Mathf.Clamp01(.5f - (d - .09f) / px);
                bool glyph = IsGlyph(icon);
                Color c = glyph ? body : Color.Lerp(Outline, body, inside);
                if (glyph) rim = inside;
                // Highlight: upper left part of the fill.
                float shine = Mathf.Clamp01(.5f - (Shape(icon, p + new Vector2(.11f, -.11f)) + .13f) / px);
                if (Highlight(icon)) c = Color.Lerp(c, light, shine * inside * .65f);
                c.a = Mathf.Max(rim, inside);
                pixels[y * Size + x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(.5f, .5f), 100);
            sprite.name = texture.name;
            Cache[(icon, fill)] = sprite;
            return sprite;
        }

        private static bool Highlight(Icon icon) =>
            icon != Icon.Speed && icon != Icon.Lock && icon != Icon.Measure && (icon < Icon.StateTick || icon > Icon.MouseWheel);

        /// <summary>
        /// Draws a thing from the baked silhouette of its model (red: shade of the model, green: coverage with the outline,
        /// alpha: coverage of the model). The fill takes the asked colour, darker where the model is dark and lighter where
        /// it is bright, so the small one-colour symbol still shows the real form. False without a baked silhouette.
        /// </summary>
        private static bool FromModel(Icon icon, Color body, Color light, Color32[] pixels)
        {
            var library = GameIcons.Library;
            var glyph = library ? library.Glyph(icon) : null;
            if (!glyph || !glyph.texture || !glyph.texture.isReadable) return false;
            var source = glyph.texture;
            if (source.width != Size || source.height != Size) return false;
            var baked = source.GetPixels32();
            Color dark = Color.Lerp(Outline, body, .5f);
            for (int i = 0; i < pixels.Length; i++)
            {
                float shade = baked[i].r / 255f, rim = baked[i].g / 255f, inside = baked[i].a / 255f;
                Color c = shade < .5f ? Color.Lerp(dark, body, shade * 2) : Color.Lerp(body, light, (shade - .5f) * 1.3f);
                c = Color.Lerp(Outline, c, inside);
                c.a = Mathf.Max(rim, inside);
                pixels[i] = c;
            }
            return true;
        }

        /// <summary>Symbol of a chain state in the logistics mode and overview (plan 7.5).</summary>
        public static Icon Of(Logistics.LineState state) => state switch
        {
            Logistics.LineState.Normal => Icon.StateTick, Logistics.LineState.Busy => Icon.StateTriangle,
            Logistics.LineState.Backlog => Icon.StateHourglass, Logistics.LineState.Broken => Icon.StateCross,
            Logistics.LineState.Water => Icon.StateDrop, Logistics.LineState.NoTaker => Icon.StateQuestion,
            _ => Icon.StateRing
        };

        /// <summary>State symbol in its state colour.</summary>
        public static Sprite State(Logistics.LineState state) => Get(Of(state), Logistics.LogisticsStats.Colour(state));

        /// <summary>
        /// Colour of a symbol when the caller names none, as a role of <see cref="UiKit"/> (#484): the gear of the
        /// expedition is orange, alien technology cyan, what moves the player mint, worth gold, danger the warning red.
        /// </summary>
        private static Color32 Default(Icon icon) => icon switch
        {
            Icon.Credits or Icon.Speed or Icon.Star => UiKit.Selection,
            Icon.Gem or Icon.Dynamite => UiKit.Pink,
            Icon.Drill or Icon.Laser or Icon.Glove or Icon.Trunk or Icon.Plasma or Icon.Rotor => UiKit.Orange,
            Icon.Backpack or Icon.Machine or Icon.Robot or Icon.Building or Icon.Borer or Icon.Excavator => UiKit.Orange,
            Icon.Fork or Icon.Lash or Icon.Grapple or Icon.Splitter or Icon.Swarm or Icon.Singularity => UiKit.Cyan,
            Icon.Collector or Icon.Crawler or Icon.Leviathan or Icon.Teleport or Icon.Blueprint => UiKit.Cyan,
            Icon.Bike or Icon.Hauler or Icon.Drone or Icon.Radius or Icon.Measure or Icon.Figure => UiKit.Mint,
            Icon.Seat => UiKit.Orange,
            >= Icon.Emote and <= Icon.Point => UiKit.Mint,
            Icon.Lock => UiKit.Muted,
            >= Icon.ActOpen and <= Icon.MouseWheel => UiKit.Paper,
            _ => UiKit.Selection
        };

        // ---- signed distance shapes (negative inside), p in [-1, 1]
        private static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;
        private static float Box(Vector2 p, Vector2 c, Vector2 half, float round = 0)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + Vector2.one * round;
            return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - round;
        }
        private static float Union(float a, float b) => Mathf.Min(a, b);
        /// <summary>Stroke from a to b with half width r.</summary>
        private static float Stroke(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }
        private static float Cut(float a, float b) => Mathf.Max(a, -b);
        private static Vector2 Rotate(Vector2 p, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(c * p.x + s * p.y, -s * p.x + c * p.y);
        }
        private static float Polygon(Vector2 p, params Vector2[] v)
        {
            float d = (p - v[0]).sqrMagnitude, sign = 1;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i], w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, b.sqrMagnitude);
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) sign = -sign;
            }
            return sign * Mathf.Sqrt(d);
        }

        /// <summary>Open tray: the lower half of a box outline.</summary>
        private static float Tray(Vector2 p) =>
            Cut(Box(p, new Vector2(0, -.5f), new Vector2(.78f, .34f), .08f), Box(p, new Vector2(0, -.34f), new Vector2(.56f, .34f)));

        private static float Chevron(Vector2 p, float y) =>
            Union(Stroke(p, new Vector2(-.56f, y - .12f), new Vector2(0, y + .4f), Line), Stroke(p, new Vector2(0, y + .4f), new Vector2(.56f, y - .12f), Line));

        private static float MouseBody(Vector2 p) => Box(p, new Vector2(0, 0), new Vector2(.56f, .84f), .5f);

        /// <summary>Glyphs (action and mouse symbols, the fun symbols) are drawn in one colour without the dark comic outline.</summary>
        public static bool IsGlyph(Icon icon) => (icon >= Icon.ActOpen && icon <= Icon.MouseWheel) || (icon >= Icon.Seat && icon <= Icon.Point);

        /// <summary>An open hand, fingers up: palm, four fingers, thumb to the left.</summary>
        private static float OpenHand(Vector2 p)
        {
            float d = Box(p, new Vector2(.04f, -.36f), new Vector2(.36f, .34f), .2f);
            d = Union(d, Stroke(p, new Vector2(-.24f, -.1f), new Vector2(-.3f, .5f), .095f));
            d = Union(d, Stroke(p, new Vector2(-.04f, -.1f), new Vector2(-.06f, .7f), .095f));
            d = Union(d, Stroke(p, new Vector2(.16f, -.1f), new Vector2(.18f, .64f), .095f));
            d = Union(d, Stroke(p, new Vector2(.34f, -.14f), new Vector2(.4f, .42f), .09f));
            return Union(d, Stroke(p, new Vector2(-.3f, -.4f), new Vector2(-.64f, -.06f), .1f));
        }

        /// <summary>A small figure: head, body, legs; the arms come from the caller.</summary>
        private static float Body(Vector2 p) => Union(Union(Circle(p, new Vector2(0, .5f), .2f), Box(p, new Vector2(0, -.02f), new Vector2(.15f, .28f), .1f)),
            Union(Stroke(p, new Vector2(-.08f, -.3f), new Vector2(-.2f, -.84f), .09f), Stroke(p, new Vector2(.08f, -.3f), new Vector2(.2f, -.84f), .09f)));

        private static float Shape(Icon icon, Vector2 p)
        {
            switch (icon)
            {
                case Icon.StateTick:
                    return Union(Stroke(p, new Vector2(-.6f, .02f), new Vector2(-.16f, -.48f), .17f), Stroke(p, new Vector2(-.16f, -.48f), new Vector2(.64f, .56f), .17f));
                case Icon.StateTriangle:
                    return Cut(Polygon(p, new Vector2(0, .8f), new Vector2(.84f, -.68f), new Vector2(-.84f, -.68f)),
                        Union(Box(p, new Vector2(0, .02f), new Vector2(.09f, .3f), .05f), Circle(p, new Vector2(0, -.46f), .1f)));
                case Icon.StateHourglass:
                    return Union(Union(Polygon(p, new Vector2(-.5f, .66f), new Vector2(.5f, .66f), new Vector2(0, 0)),
                            Polygon(p, new Vector2(0, 0), new Vector2(.5f, -.66f), new Vector2(-.5f, -.66f))),
                        Union(Box(p, new Vector2(0, .74f), new Vector2(.62f, .1f), .05f), Box(p, new Vector2(0, -.74f), new Vector2(.62f, .1f), .05f)));
                case Icon.StateCross:
                    return Union(Stroke(p, new Vector2(-.58f, -.58f), new Vector2(.58f, .58f), .19f), Stroke(p, new Vector2(-.58f, .58f), new Vector2(.58f, -.58f), .19f));
                case Icon.StateDrop:
                    return Union(Circle(p, new Vector2(0, -.26f), .52f), Polygon(p, new Vector2(0, .86f), new Vector2(.47f, -.05f), new Vector2(-.47f, -.05f)));
                case Icon.StateQuestion:
                {
                    float ring = Mathf.Max(Mathf.Abs(Circle(p, new Vector2(0, .3f), .36f)) - .14f, -Box(p, new Vector2(-.42f, -.02f), new Vector2(.42f, .32f)));
                    return Union(Union(ring, Box(p, new Vector2(0, -.18f), new Vector2(.12f, .2f), .04f)), Circle(p, new Vector2(0, -.68f), .14f));
                }
                case Icon.StateRing:
                    return Cut(Circle(p, Vector2.zero, .7f), Circle(p, Vector2.zero, .4f));
                case Icon.ActOpen:
                {
                    // Arrow into an open frame.
                    float frame = Cut(Box(p, new Vector2(.2f, 0), new Vector2(.6f, .7f), .1f), Union(Box(p, new Vector2(.2f, 0), new Vector2(.36f, .46f), .04f),
                        Box(p, new Vector2(-.5f, 0), new Vector2(.3f, .3f))));
                    float arrow = Union(Box(p, new Vector2(-.42f, 0), new Vector2(.42f, .11f)),
                        Polygon(p, new Vector2(.34f, 0), new Vector2(-.04f, .36f), new Vector2(-.04f, -.36f)));
                    return Union(frame, arrow);
                }
                case Icon.ActLoad:
                    // Arrow down into a tray.
                    return Union(Tray(p), Union(Box(p, new Vector2(0, .46f), new Vector2(Line, .34f)),
                        Polygon(p, new Vector2(0, -.2f), new Vector2(.4f, .22f), new Vector2(-.4f, .22f))));
                case Icon.ActUnload:
                    // Arrow up out of a tray.
                    return Union(Tray(p), Union(Box(p, new Vector2(0, .2f), new Vector2(Line, .34f)),
                        Polygon(p, new Vector2(0, .86f), new Vector2(.4f, .44f), new Vector2(-.4f, .44f))));
                case Icon.ActMove:
                {
                    // Four arrows from the centre.
                    float d = Union(Box(p, Vector2.zero, new Vector2(.56f, Line)), Box(p, Vector2.zero, new Vector2(Line, .56f)));
                    for (int i = 0; i < 4; i++)
                    {
                        var q = Rotate(p, i * 90);
                        d = Union(d, Polygon(q, new Vector2(.88f, 0), new Vector2(.5f, .3f), new Vector2(.5f, -.3f)));
                    }
                    return d;
                }
                case Icon.ActLink:
                {
                    // Two chain links.
                    var q = Rotate(p, 40);
                    float a = Cut(Box(q, new Vector2(-.34f, 0), new Vector2(.5f, .32f), .3f), Box(q, new Vector2(-.34f, 0), new Vector2(.28f, .1f), .1f));
                    float b = Cut(Box(q, new Vector2(.34f, 0), new Vector2(.5f, .32f), .3f), Box(q, new Vector2(.34f, 0), new Vector2(.28f, .1f), .1f));
                    return Union(a, b);
                }
                case Icon.ActUpgrade:
                    // Two chevrons pointing up.
                    return Union(Chevron(p, .2f), Chevron(p, -.36f));
                case Icon.ActPower:
                    return Union(Cut(Cut(Circle(p, new Vector2(0, -.08f), .7f), Circle(p, new Vector2(0, -.08f), .46f)), Box(p, new Vector2(0, .6f), new Vector2(.28f, .4f))),
                        Box(p, new Vector2(0, .4f), new Vector2(.11f, .42f), .08f));
                case Icon.ActMount:
                {
                    // Steering wheel.
                    float rim = Cut(Circle(p, Vector2.zero, .8f), Circle(p, Vector2.zero, .58f));
                    float spokes = Union(Box(p, new Vector2(0, .02f), new Vector2(.62f, Line)), Box(p, new Vector2(0, -.34f), new Vector2(Line, .3f)));
                    return Union(Union(rim, spokes), Circle(p, Vector2.zero, .2f));
                }
                case Icon.ActRotate:
                {
                    // Open ring with an arrow head.
                    float arc = Cut(Cut(Circle(p, Vector2.zero, .72f), Circle(p, Vector2.zero, .48f)), Box(p, new Vector2(.5f, .5f), new Vector2(.5f, .5f)));
                    return Union(arc, Polygon(p, new Vector2(.6f, -.06f), new Vector2(.28f, .46f), new Vector2(.94f, .46f)));
                }
                case Icon.ActScan:
                {
                    // Point with two wave fronts.
                    var c = new Vector2(-.52f, -.52f);
                    float waves = Mathf.Min(Mathf.Abs(Circle(p, c, .62f)) - Line, Mathf.Abs(Circle(p, c, 1.08f)) - Line);
                    waves = Mathf.Max(waves, .12f - Mathf.Min(p.x - c.x, p.y - c.y));
                    return Union(Circle(p, c, .24f), waves);
                }
                case Icon.ActBuild:
                {
                    // Hammer.
                    var q = Rotate(p, 45);
                    return Union(Box(q, new Vector2(0, -.2f), new Vector2(Line, .68f), .06f), Box(q, new Vector2(0, .56f), new Vector2(.5f, .22f), .08f));
                }
                case Icon.ActMine:
                {
                    // Pick: curved head on a handle.
                    var q = Rotate(p, 45);
                    float head = Cut(Cut(Circle(q, new Vector2(0, -.3f), 1f), Circle(q, new Vector2(0, -.46f), .96f)), Box(q, new Vector2(0, -.7f), new Vector2(1.2f, .86f)));
                    return Union(head, Box(q, new Vector2(0, -.2f), new Vector2(Line, .72f), .06f));
                }
                case Icon.ActList:
                    return Union(Union(Box(p, new Vector2(0, .5f), new Vector2(.7f, .11f), .08f), Box(p, Vector2.zero, new Vector2(.7f, .11f), .08f)),
                        Box(p, new Vector2(0, -.5f), new Vector2(.7f, .11f), .08f));
                case Icon.ActThrow:
                    // Ball with a throw arc.
                    return Union(Circle(p, new Vector2(.42f, .34f), .3f), Mathf.Max(Mathf.Abs(Circle(p, new Vector2(.1f, -.9f), 1.1f)) - Line,
                        Mathf.Max(p.x - .1f, -(p.y + .5f))));
                case Icon.ActWalk:
                    // Arrow forward.
                    return Union(Box(p, new Vector2(-.2f, 0), new Vector2(.5f, Line), .06f), Polygon(p, new Vector2(.84f, 0), new Vector2(.2f, .5f), new Vector2(.2f, -.5f)));
                case Icon.ActJump:
                    return Union(Box(p, new Vector2(0, -.3f), new Vector2(Line, .42f), .06f), Polygon(p, new Vector2(0, .84f), new Vector2(.5f, .14f), new Vector2(-.5f, .14f)));
                case Icon.ActFlow:
                    // Three dashes: material on its way.
                    return Union(Union(Box(p, new Vector2(-.6f, 0), new Vector2(.2f, .13f), .08f), Box(p, new Vector2(-.02f, 0), new Vector2(.2f, .13f), .08f)),
                        Polygon(p, new Vector2(.88f, 0), new Vector2(.4f, .38f), new Vector2(.4f, -.38f)));
                case Icon.MouseLeft:
                    return Cut(MouseBody(p), Box(p, new Vector2(-.27f, .46f), new Vector2(.2f, .26f), .06f));
                case Icon.MouseRight:
                    return Cut(MouseBody(p), Box(p, new Vector2(.27f, .46f), new Vector2(.2f, .26f), .06f));
                case Icon.MouseWheel:
                    return Cut(MouseBody(p), Box(p, new Vector2(0, .44f), new Vector2(.09f, .22f), .08f));
                case Icon.Credits:
                    // Coin: ring plus an upright bar.
                    return Union(Cut(Circle(p, Vector2.zero, .8f), Circle(p, Vector2.zero, .56f)), Box(p, Vector2.zero, new Vector2(.11f, .4f), .06f));
                case Icon.Gem:
                    return Polygon(p, new Vector2(0, -.82f), new Vector2(.72f, .12f), new Vector2(.4f, .62f), new Vector2(-.4f, .62f), new Vector2(-.72f, .12f));
                case Icon.Drill:
                {
                    var q = Rotate(p, -35);
                    float body = Box(q, new Vector2(-.2f, 0), new Vector2(.42f, .26f), .12f);
                    float bit = Polygon(q, new Vector2(.18f, .2f), new Vector2(.86f, 0), new Vector2(.18f, -.2f));
                    float grip = Box(q, new Vector2(-.42f, -.42f), new Vector2(.13f, .3f), .08f);
                    return Union(Union(body, bit), grip);
                }
                case Icon.Laser:
                {
                    var q = Rotate(p, -35);
                    float body = Box(q, new Vector2(-.25f, 0), new Vector2(.38f, .22f), .14f);
                    float beam = Box(q, new Vector2(.5f, 0), new Vector2(.4f, .07f), .05f);
                    float grip = Box(q, new Vector2(-.42f, -.4f), new Vector2(.12f, .28f), .08f);
                    return Union(Union(body, beam), grip);
                }
                case Icon.Glove:
                {
                    float palm = Box(p, new Vector2(0, -.2f), new Vector2(.42f, .42f), .2f);
                    float fingers = Box(p, new Vector2(0, .42f), new Vector2(.4f, .3f), .14f);
                    float thumb = Box(Rotate(p - new Vector2(-.52f, -.05f), 30), Vector2.zero, new Vector2(.12f, .26f), .1f);
                    return Union(Union(palm, fingers), thumb);
                }
                case Icon.Trunk:
                {
                    float body = Circle(p, new Vector2(-.25f, .25f), .45f);
                    float hose = Box(Rotate(p - new Vector2(.2f, -.25f), 40), Vector2.zero, new Vector2(.5f, .14f), .12f);
                    float nozzle = Circle(p, new Vector2(.55f, -.55f), .22f);
                    return Union(Union(body, hose), nozzle);
                }
                case Icon.Plasma:
                {
                    float orb = Circle(p, Vector2.zero, .5f);
                    float spikes = Mathf.Min(Polygon(p, new Vector2(0, .92f), new Vector2(.16f, .4f), new Vector2(-.16f, .4f)),
                        Polygon(Rotate(p, 120), new Vector2(0, .92f), new Vector2(.16f, .4f), new Vector2(-.16f, .4f)));
                    return Union(orb, Mathf.Min(spikes, Polygon(Rotate(p, 240), new Vector2(0, .92f), new Vector2(.16f, .4f), new Vector2(-.16f, .4f))));
                }
                case Icon.Rotor:
                {
                    float a = Circle(p, new Vector2(-.38f, 0), .36f);
                    float b = Circle(p, new Vector2(.38f, 0), .36f);
                    return Union(Union(a, b), Box(p, new Vector2(0, -.4f), new Vector2(.55f, .14f), .1f));
                }
                case Icon.Radius:
                    return Union(Cut(Circle(p, Vector2.zero, .8f), Circle(p, Vector2.zero, .58f)), Circle(p, Vector2.zero, .22f));
                case Icon.Speed:
                    return Polygon(p, new Vector2(.15f, .9f), new Vector2(-.5f, -.05f), new Vector2(-.02f, -.05f), new Vector2(-.18f, -.9f),
                        new Vector2(.5f, .12f), new Vector2(.04f, .12f));
                case Icon.Backpack:
                {
                    // A pack from the front: carrying loop, the flap across it and a pocket below (not the padlock it resembled).
                    float body = Box(p, new Vector2(0, -.14f), new Vector2(.6f, .62f), .24f);
                    float loop = Cut(Box(p, new Vector2(0, .58f), new Vector2(.26f, .2f), .16f), Box(p, new Vector2(0, .54f), new Vector2(.13f, .12f), .08f));
                    float flap = Box(p, new Vector2(0, .1f), new Vector2(.7f, .04f));
                    float pocket = Mathf.Abs(Box(p, new Vector2(0, -.4f), new Vector2(.32f, .18f), .08f)) - .04f;
                    float straps = Union(Box(p, new Vector2(-.72f, -.2f), new Vector2(.07f, .36f), .06f), Box(p, new Vector2(.72f, -.2f), new Vector2(.07f, .36f), .06f));
                    return Union(Union(Cut(body, Union(flap, pocket)), loop), straps);
                }
                case Icon.Bike:
                {
                    float hull = Box(Rotate(p, 8), new Vector2(0, .12f), new Vector2(.75f, .2f), .2f);
                    float seat = Box(p, new Vector2(-.15f, .38f), new Vector2(.28f, .1f), .08f);
                    float pad = Union(Box(p, new Vector2(-.45f, -.38f), new Vector2(.25f, .08f), .08f), Box(p, new Vector2(.45f, -.38f), new Vector2(.25f, .08f), .08f));
                    return Union(Union(hull, seat), pad);
                }
                case Icon.Hauler:
                    return Union(Box(p, new Vector2(0, .05f), new Vector2(.8f, .38f), .2f),
                        Union(Box(p, new Vector2(-.45f, -.5f), new Vector2(.22f, .08f), .08f), Box(p, new Vector2(.45f, -.5f), new Vector2(.22f, .08f), .08f)));
                case Icon.Machine:
                    return Union(Box(p, new Vector2(0, -.45f), new Vector2(.7f, .2f), .1f), Union(Box(p, new Vector2(0, .1f), new Vector2(.18f, .6f), .08f),
                        Polygon(p, new Vector2(-.2f, -.25f), new Vector2(.2f, -.25f), new Vector2(0, -.85f))));
                case Icon.Teleport:
                    return Union(Cut(Box(p, new Vector2(0, -.55f), new Vector2(.75f, .16f), .15f), Box(p, new Vector2(0, -.55f), new Vector2(.5f, .02f))),
                        Cut(Circle(p, new Vector2(0, .2f), .5f), Circle(p, new Vector2(0, .2f), .34f)));
                case Icon.Dynamite:
                {
                    // Two tilted sticks with a fuse and a spark.
                    var q = Rotate(p, -20);
                    float sticks = Union(Box(q, new Vector2(-.2f, -.12f), new Vector2(.17f, .58f), .1f),
                        Box(q, new Vector2(.2f, -.12f), new Vector2(.17f, .58f), .1f));
                    float fuse = Box(q, new Vector2(.2f, .58f), new Vector2(.04f, .16f), .03f);
                    return Union(Union(sticks, fuse), Circle(q, new Vector2(.24f, .8f), .12f));
                }
                case Icon.Fork:
                {
                    // Two floating tines over a stem, a sound ring between them.
                    float tines = Union(Box(p, new Vector2(-.3f, .3f), new Vector2(.1f, .45f), .1f), Box(p, new Vector2(.3f, .3f), new Vector2(.1f, .45f), .1f));
                    float stem = Box(p, new Vector2(0, -.55f), new Vector2(.12f, .3f), .1f);
                    return Union(Union(tines, stem), Cut(Circle(p, new Vector2(0, -.12f), .3f), Circle(p, new Vector2(0, -.12f), .17f)));
                }
                case Icon.Lash:
                {
                    // Two crystal nodes joined by a curved thread.
                    float a = Polygon(p, new Vector2(-.62f, -.82f), new Vector2(-.4f, -.5f), new Vector2(-.62f, -.18f), new Vector2(-.84f, -.5f));
                    float b = Polygon(p, new Vector2(.62f, .18f), new Vector2(.84f, .5f), new Vector2(.62f, .82f), new Vector2(.4f, .5f));
                    float arc = Mathf.Abs(Circle(p, new Vector2(.35f, -.55f), .95f)) - .07f;
                    return Union(Union(a, b), Mathf.Max(arc, Box(p, Vector2.zero, new Vector2(.62f, .62f))));
                }
                case Icon.Grapple:
                    // Lens ring with a plug rising out of it.
                    return Union(Cut(Box(p, new Vector2(0, -.45f), new Vector2(.75f, .22f), .2f), Box(p, new Vector2(0, -.45f), new Vector2(.42f, .08f), .06f)),
                        Box(p, new Vector2(0, .32f), new Vector2(.26f, .4f), .12f));
                case Icon.Splitter:
                {
                    // Opened shells around a hollow tube.
                    float shells = Union(Polygon(p, new Vector2(-.85f, 0), new Vector2(-.3f, .75f), new Vector2(-.3f, -.75f)),
                        Polygon(p, new Vector2(.85f, 0), new Vector2(.3f, -.75f), new Vector2(.3f, .75f)));
                    return Union(shells, Cut(Circle(p, Vector2.zero, .26f), Circle(p, Vector2.zero, .12f)));
                }
                case Icon.Swarm:
                {
                    float d = Circle(p, new Vector2(-.4f, .35f), .2f);
                    d = Union(d, Circle(p, new Vector2(.35f, .45f), .16f));
                    d = Union(d, Circle(p, new Vector2(0, -.05f), .26f));
                    d = Union(d, Circle(p, new Vector2(-.45f, -.45f), .14f));
                    return Union(d, Circle(p, new Vector2(.45f, -.35f), .2f));
                }
                case Icon.Singularity:
                    // Dark core with a wide accretion rim.
                    return Union(Circle(p, Vector2.zero, .34f), Cut(Box(Rotate(p, 20), Vector2.zero, new Vector2(.88f, .14f), .14f), Circle(p, Vector2.zero, .44f)));
                case Icon.Collector:
                    // Ray-shaped glider with a collecting lens.
                    return Cut(Polygon(p, new Vector2(-.9f, -.1f), new Vector2(0, .55f), new Vector2(.9f, -.1f), new Vector2(0, -.4f)),
                        Circle(p, new Vector2(0, .02f), .16f));
                case Icon.Crawler:
                {
                    float shell = Polygon(p, new Vector2(-.6f, -.1f), new Vector2(-.25f, .5f), new Vector2(.25f, .5f), new Vector2(.6f, -.1f), new Vector2(0, -.25f));
                    float legs = Union(Box(Rotate(p - new Vector2(-.55f, -.45f), -30), Vector2.zero, new Vector2(.06f, .25f), .05f),
                        Box(Rotate(p - new Vector2(.55f, -.45f), 30), Vector2.zero, new Vector2(.06f, .25f), .05f));
                    return Union(Union(shell, legs), Box(p, new Vector2(0, -.55f), new Vector2(.06f, .25f), .05f));
                }
                case Icon.Leviathan:
                    // Long body with a ringed maw.
                    return Union(Cut(Circle(p, new Vector2(.42f, 0), .45f), Circle(p, new Vector2(.42f, 0), .24f)),
                        Box(p, new Vector2(-.3f, 0), new Vector2(.5f, .26f), .24f));
                case Icon.Lock:
                    return Union(Box(p, new Vector2(0, -.25f), new Vector2(.55f, .42f), .14f), Cut(Circle(p, new Vector2(0, .3f), .4f), Circle(p, new Vector2(0, .3f), .22f)));
                case Icon.Robot:
                {
                    // Head with two eyes and an antenna on a short body with tracks.
                    float head = Cut(Box(p, new Vector2(0, .22f), new Vector2(.52f, .34f), .14f),
                        Union(Circle(p, new Vector2(-.22f, .24f), .11f), Circle(p, new Vector2(.22f, .24f), .11f)));
                    float antenna = Union(Box(p, new Vector2(0, .68f), new Vector2(.05f, .14f)), Circle(p, new Vector2(0, .84f), .1f));
                    float body = Union(Box(p, new Vector2(0, -.34f), new Vector2(.34f, .2f), .08f), Box(p, new Vector2(0, -.7f), new Vector2(.6f, .14f), .14f));
                    return Union(Union(head, antenna), body);
                }
                case Icon.Blueprint:
                {
                    // A sheet with its drawing grid, rolled up at the left edge, and a pen lying across it.
                    var q = Rotate(p, 6);
                    float lines = Union(Union(Box(q, new Vector2(.12f, .2f), new Vector2(.66f, .035f)), Box(q, new Vector2(.12f, -.2f), new Vector2(.66f, .035f))),
                        Union(Box(q, new Vector2(-.14f, 0), new Vector2(.035f, .5f)), Box(q, new Vector2(.36f, 0), new Vector2(.035f, .5f))));
                    float sheet = Cut(Box(q, new Vector2(.1f, 0), new Vector2(.72f, .58f), .06f), lines);
                    float roll = Box(q, new Vector2(-.7f, 0), new Vector2(.16f, .66f), .16f);
                    var pen = Rotate(p - new Vector2(.2f, -.12f), -42);
                    float shaft = Box(pen, new Vector2(.1f, 0), new Vector2(.56f, .11f), .04f);
                    float tip = Polygon(pen, new Vector2(-.46f, .11f), new Vector2(-.8f, 0), new Vector2(-.46f, -.11f));
                    return Union(Cut(Union(sheet, roll), Box(pen, new Vector2(-.06f, 0), new Vector2(.82f, .2f), .04f)), Union(shaft, tip));
                }
                case Icon.Building:
                    // A hall with a gabled roof and its gate.
                    return Cut(Polygon(p, new Vector2(-.76f, -.72f), new Vector2(-.76f, .12f), new Vector2(0, .76f), new Vector2(.76f, .12f), new Vector2(.76f, -.72f)),
                        Box(p, new Vector2(0, -.46f), new Vector2(.24f, .28f)));
                case Icon.Measure:
                {
                    // A dimension line: two end marks and an arrow between them.
                    float ends = Union(Box(p, new Vector2(-.8f, 0), new Vector2(Line * .8f, .56f), .04f), Box(p, new Vector2(.8f, 0), new Vector2(Line * .8f, .56f), .04f));
                    float line = Box(p, Vector2.zero, new Vector2(.4f, Line * .8f));
                    float heads = Union(Polygon(p, new Vector2(-.66f, 0), new Vector2(-.3f, .3f), new Vector2(-.3f, -.3f)),
                        Polygon(p, new Vector2(.66f, 0), new Vector2(.3f, -.3f), new Vector2(.3f, .3f)));
                    return Union(ends, Union(line, heads));
                }
                case Icon.Borer:
                {
                    // Tunnel borer from the side: a cutting cone ahead of a hull on tracks.
                    float cone = Polygon(p, new Vector2(.9f, .08f), new Vector2(.2f, .62f), new Vector2(.2f, -.46f));
                    float hull = Box(p, new Vector2(-.32f, .1f), new Vector2(.52f, .4f), .12f);
                    return Union(Union(cone, hull), Box(p, new Vector2(-.3f, -.62f), new Vector2(.6f, .16f), .16f));
                }
                case Icon.Excavator:
                {
                    // Bucket wheel on its boom, the house on tracks behind it.
                    var hub = new Vector2(.46f, .34f);
                    float wheel = Cut(Circle(p, hub, .44f), Circle(p, hub, .2f));
                    for (int i = 0; i < 6; i++)
                        wheel = Union(wheel, Box(Rotate(p - hub, i * 60), new Vector2(0, .5f), new Vector2(.1f, .1f), .03f));
                    float boom = Stroke(p, new Vector2(-.42f, -.16f), hub, .09f);
                    float house = Box(p, new Vector2(-.46f, -.22f), new Vector2(.32f, .26f), .08f);
                    return Union(Union(wheel, boom), Union(house, Box(p, new Vector2(-.4f, -.7f), new Vector2(.5f, .14f), .14f)));
                }
                case Icon.Drone:
                {
                    // Seen from above: a body with four arms and their rotors.
                    float d = Box(p, Vector2.zero, new Vector2(.24f, .24f), .1f);
                    for (int i = 0; i < 4; i++)
                    {
                        var q = Rotate(p, 45 + i * 90);
                        d = Union(d, Box(q, new Vector2(.36f, 0), new Vector2(.3f, .07f)));
                        d = Union(d, Cut(Circle(q, new Vector2(.68f, 0), .28f), Circle(q, new Vector2(.68f, 0), .14f)));
                    }
                    return d;
                }
                case Icon.Seat:
                    // Armchair from the side: back, seat, arm rest, two legs.
                    return Union(Union(Box(p, new Vector2(-.5f, .12f), new Vector2(.15f, .62f), .12f), Box(p, new Vector2(.04f, -.22f), new Vector2(.66f, .15f), .1f)),
                        Union(Union(Box(p, new Vector2(-.5f, -.62f), new Vector2(.09f, .24f), .04f), Box(p, new Vector2(.56f, -.62f), new Vector2(.09f, .24f), .04f)),
                            Union(Box(p, new Vector2(.5f, .04f), new Vector2(.09f, .22f), .04f), Box(p, new Vector2(.2f, .26f), new Vector2(.42f, .09f), .08f))));
                case Icon.Emote:
                {
                    // A laughing face.
                    float eyes = Union(Circle(p, new Vector2(-.3f, .22f), .12f), Circle(p, new Vector2(.3f, .22f), .12f));
                    float mouth = Mathf.Max(Circle(p, new Vector2(0, -.08f), .46f), p.y + .12f);
                    return Cut(Circle(p, Vector2.zero, .84f), Union(eyes, mouth));
                }
                case Icon.Hand:
                    // Waving: the hand a little tilted, two short arcs of movement beside it.
                    return Union(OpenHand(Rotate(p - new Vector2(-.12f, -.04f), -14) / .86f) * .86f,
                        Union(Stroke(p, new Vector2(.62f, .5f), new Vector2(.78f, .2f), .07f), Stroke(p, new Vector2(.74f, -.06f), new Vector2(.84f, -.3f), .07f)));
                case Icon.HighFive:
                {
                    // A hand and the burst of the clap above it.
                    float hand = OpenHand((p - new Vector2(-.14f, -.2f)) / .8f) * .8f;
                    float burst = Union(Stroke(p, new Vector2(.52f, .52f), new Vector2(.8f, .8f), .075f),
                        Union(Stroke(p, new Vector2(.6f, .22f), new Vector2(.9f, .26f), .075f), Stroke(p, new Vector2(.3f, .66f), new Vector2(.34f, .92f), .075f)));
                    return Union(hand, burst);
                }
                case Icon.Clap:
                {
                    // Two hands meeting, sparks above.
                    float left = Box(Rotate(p - new Vector2(-.26f, -.2f), 24), Vector2.zero, new Vector2(.2f, .52f), .18f);
                    float right = Box(Rotate(p - new Vector2(.26f, -.2f), -24), Vector2.zero, new Vector2(.2f, .52f), .18f);
                    float sparks = Union(Stroke(p, new Vector2(0, .56f), new Vector2(0, .86f), .075f),
                        Union(Stroke(p, new Vector2(-.34f, .5f), new Vector2(-.56f, .74f), .075f), Stroke(p, new Vector2(.34f, .5f), new Vector2(.56f, .74f), .075f)));
                    return Union(Union(left, right), sparks);
                }
                case Icon.Note:
                {
                    // Two notes on one beam: dancing.
                    float heads = Union(Circle(p, new Vector2(-.44f, -.52f), .24f), Circle(p, new Vector2(.36f, -.38f), .24f));
                    float stems = Union(Box(p, new Vector2(-.26f, .06f), new Vector2(.07f, .6f)), Box(p, new Vector2(.54f, .2f), new Vector2(.07f, .6f)));
                    float beam = Polygon(p, new Vector2(-.33f, .66f), new Vector2(.61f, .8f), new Vector2(.61f, .5f), new Vector2(-.33f, .36f));
                    return Union(Union(heads, stems), beam);
                }
                case Icon.Cheer:
                    // A figure with both arms up.
                    return Union(Body(p), Union(Stroke(p, new Vector2(-.14f, .2f), new Vector2(-.56f, .74f), .09f), Stroke(p, new Vector2(.14f, .2f), new Vector2(.56f, .74f), .09f)));
                case Icon.Shrug:
                    // A figure with both forearms out and the palms up.
                    return Union(Body(p), Union(Union(Stroke(p, new Vector2(-.14f, .2f), new Vector2(-.46f, -.02f), .09f), Stroke(p, new Vector2(-.46f, -.02f), new Vector2(-.76f, .2f), .09f)),
                        Union(Stroke(p, new Vector2(.14f, .2f), new Vector2(.46f, -.02f), .09f), Stroke(p, new Vector2(.46f, -.02f), new Vector2(.76f, .2f), .09f))));
                case Icon.Point:
                    // A figure with one arm stretched out to the side.
                    return Union(Body(p - new Vector2(-.22f, 0)), Union(Stroke(p, new Vector2(-.08f, .2f), new Vector2(.62f, .3f), .09f),
                        Polygon(p, new Vector2(.94f, .34f), new Vector2(.58f, .56f), new Vector2(.62f, .08f))));
                case Icon.Figure:
                    // Head and shoulders.
                    return Union(Circle(p, new Vector2(0, .4f), .34f),
                        Mathf.Max(Box(p, new Vector2(0, -.62f), new Vector2(.66f, .56f), .5f), -(p.y + .86f)));
                default:
                {
                    // Five-pointed star.
                    var v = new Vector2[10];
                    for (int i = 0; i < 10; i++)
                    {
                        float a = Mathf.PI / 2 + i * Mathf.PI / 5;
                        float r = i % 2 == 0 ? .85f : .38f;
                        v[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                    }
                    return Polygon(p, v);
                }
            }
        }
    }
}
