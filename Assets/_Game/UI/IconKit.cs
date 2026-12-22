using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>Flat cartoon icons, deliberately not copies of the 3D models (see Paket 5).</summary>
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
        MouseLeft, MouseRight, MouseWheel
    }

    /// <summary>
    /// Generates the UI icons at runtime from simple shapes (signed distances): dark navy outline, flat fill, one
    /// highlight. One 96 px sprite per icon and colour, cached for the session. No texture assets needed.
    /// </summary>
    public static class IconKit
    {
        private const int Size = 96;
        private static readonly Dictionary<(Icon, Color32), Sprite> Cache = new Dictionary<(Icon, Color32), Sprite>();
        private static readonly Color Outline = new Color(.11f, .10f, .25f, 1);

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

        private static bool Highlight(Icon icon) => icon != Icon.Speed && icon != Icon.Lock && icon < Icon.StateTick;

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

        private static Color32 Default(Icon icon) => icon switch
        {
            Icon.Credits => new Color32(255, 210, 63, 255), Icon.Gem => new Color32(247, 107, 219, 255),
            Icon.Drill => new Color32(98, 222, 190, 255), Icon.Laser => new Color32(255, 120, 196, 255),
            Icon.Glove => new Color32(255, 160, 60, 255), Icon.Trunk => new Color32(150, 120, 240, 255),
            Icon.Plasma => new Color32(110, 200, 255, 255), Icon.Rotor => new Color32(255, 90, 110, 255),
            Icon.Radius => new Color32(110, 230, 160, 255), Icon.Speed => new Color32(255, 210, 63, 255),
            Icon.Backpack => new Color32(255, 150, 80, 255), Icon.Bike => new Color32(80, 210, 220, 255),
            Icon.Hauler => new Color32(200, 160, 255, 255), Icon.Machine => new Color32(255, 180, 80, 255),
            Icon.Teleport => new Color32(180, 120, 255, 255), Icon.Lock => new Color32(170, 176, 210, 255),
            Icon.Dynamite => new Color32(235, 64, 52, 255),
            Icon.Fork => new Color32(64, 232, 220, 255), Icon.Lash => new Color32(255, 70, 200, 255),
            Icon.Grapple => new Color32(160, 110, 255, 255), Icon.Splitter => new Color32(120, 255, 190, 255),
            Icon.Swarm => new Color32(200, 255, 80, 255), Icon.Singularity => new Color32(124, 104, 196, 255),
            Icon.Collector => new Color32(90, 220, 255, 255), Icon.Crawler => new Color32(250, 120, 230, 255),
            Icon.Leviathan => new Color32(255, 130, 60, 255),
            >= Icon.ActOpen => new Color32(244, 240, 226, 255),
            _ => new Color32(255, 230, 120, 255)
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
            Union(Stroke(p, new Vector2(-.56f, y - .12f), new Vector2(0, y + .4f), .12f), Stroke(p, new Vector2(0, y + .4f), new Vector2(.56f, y - .12f), .12f));

        private static float MouseBody(Vector2 p) => Box(p, new Vector2(0, 0), new Vector2(.56f, .84f), .5f);

        /// <summary>Glyphs (action and mouse symbols) are drawn in one colour without the dark comic outline.</summary>
        public static bool IsGlyph(Icon icon) => icon >= Icon.ActOpen;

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
                    return Union(Tray(p), Union(Box(p, new Vector2(0, .46f), new Vector2(.12f, .34f)),
                        Polygon(p, new Vector2(0, -.2f), new Vector2(.4f, .22f), new Vector2(-.4f, .22f))));
                case Icon.ActUnload:
                    // Arrow up out of a tray.
                    return Union(Tray(p), Union(Box(p, new Vector2(0, .2f), new Vector2(.12f, .34f)),
                        Polygon(p, new Vector2(0, .86f), new Vector2(.4f, .44f), new Vector2(-.4f, .44f))));
                case Icon.ActMove:
                {
                    // Four arrows from the centre.
                    float d = Union(Box(p, Vector2.zero, new Vector2(.56f, .1f)), Box(p, Vector2.zero, new Vector2(.1f, .56f)));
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
                    float spokes = Union(Box(p, new Vector2(0, .02f), new Vector2(.62f, .1f)), Box(p, new Vector2(0, -.34f), new Vector2(.1f, .3f)));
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
                    float waves = Mathf.Min(Mathf.Abs(Circle(p, c, .62f)) - .09f, Mathf.Abs(Circle(p, c, 1.08f)) - .09f);
                    waves = Mathf.Max(waves, .12f - Mathf.Min(p.x - c.x, p.y - c.y));
                    return Union(Circle(p, c, .24f), waves);
                }
                case Icon.ActBuild:
                {
                    // Hammer.
                    var q = Rotate(p, 45);
                    return Union(Box(q, new Vector2(0, -.2f), new Vector2(.1f, .68f), .06f), Box(q, new Vector2(0, .56f), new Vector2(.5f, .22f), .08f));
                }
                case Icon.ActMine:
                {
                    // Pick: curved head on a handle.
                    var q = Rotate(p, 45);
                    float head = Cut(Cut(Circle(q, new Vector2(0, -.3f), 1f), Circle(q, new Vector2(0, -.46f), .96f)), Box(q, new Vector2(0, -.7f), new Vector2(1.2f, .86f)));
                    return Union(head, Box(q, new Vector2(0, -.2f), new Vector2(.1f, .72f), .06f));
                }
                case Icon.ActList:
                    return Union(Union(Box(p, new Vector2(0, .5f), new Vector2(.7f, .11f), .08f), Box(p, Vector2.zero, new Vector2(.7f, .11f), .08f)),
                        Box(p, new Vector2(0, -.5f), new Vector2(.7f, .11f), .08f));
                case Icon.ActThrow:
                    // Ball with a throw arc.
                    return Union(Circle(p, new Vector2(.42f, .34f), .3f), Mathf.Max(Mathf.Abs(Circle(p, new Vector2(.1f, -.9f), 1.1f)) - .08f,
                        Mathf.Max(p.x - .1f, -(p.y + .5f))));
                case Icon.ActWalk:
                    // Arrow forward.
                    return Union(Box(p, new Vector2(-.2f, 0), new Vector2(.5f, .14f), .06f), Polygon(p, new Vector2(.84f, 0), new Vector2(.2f, .5f), new Vector2(.2f, -.5f)));
                case Icon.ActJump:
                    return Union(Box(p, new Vector2(0, -.3f), new Vector2(.14f, .42f), .06f), Polygon(p, new Vector2(0, .84f), new Vector2(.5f, .14f), new Vector2(-.5f, .14f)));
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
                    return Union(Box(p, new Vector2(0, -.1f), new Vector2(.55f, .62f), .26f), Cut(Circle(p, new Vector2(0, .58f), .3f), Circle(p, new Vector2(0, .58f), .15f)));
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
