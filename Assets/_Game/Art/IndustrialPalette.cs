using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Colour scheme „Stahlflut“ for the industrial equipment (ENTSCHEIDUNGEN #269): deep petrol paint, graphite
    /// structure, steel grey metal, oxide red drives, chalk white details and ice blue lights.
    /// <para>The models carry their colours as vertex colours, so a part can only be repainted where the export kept one
    /// material slot per colour: the slot's single source colour is turned into the target with the finish's
    /// <c>_Tint</c> (target / source in linear space). Models with one mixed slot (<c>PH_finish</c>, <c>SE_Finish</c>:
    /// vehicles, robots, buildings, masts, space elevator) cannot be repainted this way and keep their colours.</para>
    /// Pure table plus a small material cache; only <see cref="ModelLibrary.Spawn(GameObject, Transform, Material, bool)"/> uses it.
    /// </summary>
    public static class IndustrialPalette
    {
        // sRGB base colours before lighting.
        public static readonly Color32 Petrol = Hex(0x20585C), Graphite = Hex(0x252D35), Steel = Hex(0x839497),
            OxideRed = Hex(0x9E3040), Chalk = Hex(0xDADFD6), IceBlue = Hex(0x82E5F5);

        // Shades of the six base colours, so neighbouring parts of one colour family still read as separate pieces.
        private static readonly Color32 GraphitePaint = Hex(0x2D3741), GraphiteLight = Hex(0x353F49), GraphiteWorn = Hex(0x46525A),
            SteelDark = Hex(0x66757A), SteelBit = Hex(0x74858A), SteelBright = Hex(0x9AABAE), SteelPanelDark = Hex(0x68777A),
            RedBright = Hex(0xB03848), RedDark = Hex(0x7A2532);

        /// <summary>One repainted slot: the colour baked into the model and the colour it gets.</summary>
        public readonly struct Paint
        {
            public readonly Color32 Source, Target;
            public Paint(Color32 source, Color32 target) { Source = source; Target = target; }

            /// <summary>Linear factor per channel: the shader multiplies the linearised vertex colour with it.</summary>
            public Vector3 Factor
            {
                get
                {
                    Color s = ((Color)Source).linear, t = ((Color)Target).linear;
                    return new Vector3(t.r / Mathf.Max(s.r, 1e-4f), t.g / Mathf.Max(s.g, 1e-4f), t.b / Mathf.Max(s.b, 1e-4f));
                }
            }

            /// <summary>
            /// Value for the <c>_Tint</c> colour property. Unity converts colour properties from sRGB to linear on upload
            /// (also above 1), so the linear factor is stored gamma encoded and arrives in the shader as <see cref="Factor"/>.
            /// </summary>
            public Color Tint
            {
                get
                {
                    var f = Factor;
                    return new Color(Mathf.LinearToGammaSpace(f.x), Mathf.LinearToGammaSpace(f.y), Mathf.LinearToGammaSpace(f.z), 1);
                }
            }
        }

        /// <summary>
        /// Hand tool kit (Tools/Blender/werkzeuge, slot names without the <c>PH_</c> prefix). Source colours are the
        /// kit's palette as measured in the imported meshes. Vents, screens, glass and warning lights stay as authored.
        /// </summary>
        private static readonly Dictionary<string, Paint> ToolKit = new Dictionary<string, Paint>
        {
            // Painted housing and its collars, clamping rings, knobs and trigger ribs.
            ["orange"] = new Paint(Hex(0xF76E0D), Petrol),
            ["orange_dark"] = new Paint(Hex(0xC7540F), OxideRed),
            // Side panels and grip shells.
            ["cream"] = new Paint(Hex(0xDBC299), Steel),
            ["cream_dark"] = new Paint(Hex(0xB89E75), SteelPanelDark),
            ["cream_light"] = new Paint(Hex(0xE8D6B3), Chalk),
            // Gearboxes, bases and other mechanical undersides.
            ["gunmetal_dark"] = new Paint(Hex(0x404045), GraphitePaint),
            ["gunmetal"] = new Paint(Hex(0x66666B), GraphiteWorn),
            ["bronze_dark"] = new Paint(Hex(0x544D45), GraphitePaint),
            ["motor"] = new Paint(Hex(0x85858A), Steel),
            // Grips, rubber, hoses.
            ["rubber"] = new Paint(Hex(0x303036), Graphite),
            ["rubber_light"] = new Paint(Hex(0x45454A), GraphiteLight),
            ["frame_dark"] = new Paint(Hex(0x292B33), Graphite),
            ["pad"] = new Paint(Hex(0x4D4A4A), GraphiteLight),
            ["hose"] = new Paint(Hex(0x7A6B61), GraphiteLight),
            ["handle_metal"] = new Paint(Hex(0x807366), GraphiteWorn),
            // Bare metal: bits, cutting edges, rings, screws.
            ["steel"] = new Paint(Hex(0x999999), Steel),
            ["steel_dark"] = new Paint(Hex(0x666669), SteelDark),
            ["steel_warm"] = new Paint(Hex(0x948A7D), Steel),
            ["bit"] = new Paint(Hex(0x7A736B), SteelBit),
            ["brass"] = new Paint(Hex(0xBDA170), SteelBright),
            ["carbide"] = new Paint(Hex(0xA89E8F), SteelBright),
            ["crown_silver"] = new Paint(Hex(0xCCC4B8), SteelBright),
            // Drive coils of the plasma drill.
            ["copper"] = new Paint(Hex(0xDB7A38), OxideRed),
            ["copper_bright"] = new Paint(Hex(0xF2944D), RedBright),
            ["copper_dark"] = new Paint(Hex(0x8C4521), RedDark),
            // Decorative operating lights (charge bars, lenses); amber warning lights are not listed.
            ["glow_cyan"] = new Paint(Hex(0x1ADBFF), IceBlue),
            ["glow_balken_1"] = new Paint(Hex(0x1ADBFF), IceBlue),
            ["glow_balken_2"] = new Paint(Hex(0x1ADBFF), IceBlue),
            ["glow_balken_3"] = new Paint(Hex(0x1ADBFF), IceBlue),
            ["glow_linse"] = new Paint(Hex(0x1ADBFF), IceBlue),
            ["glow_heck"] = new Paint(Hex(0x1ADBFF), IceBlue),
            ["glow_tube"] = new Paint(Hex(0x0AC7EB), IceBlue),
        };

        /// <summary>Slots whose baked colour differs from the kit palette in one model.</summary>
        private static readonly Dictionary<(string model, string slot), Paint> Exceptions = new Dictionary<(string, string), Paint>
        {
            [("SuctionTrunk", "cream_light")] = new Paint(Hex(0xFFF2D6), Chalk),
            [("SuctionTrunk", "steel_warm")] = new Paint(Hex(0x94877A), Steel),
        };

        /// <summary>Models of the hand tool kit by FBX name. Alien tools, containers and figures are deliberately absent.</summary>
        private static readonly HashSet<string> ToolModels = new HashSet<string>
        {
            "HandDrill", "LaserPick", "DrillGlove", "SuctionTrunk", "PlasmaDrill", "TwinRotorDrill", "ResidueScanner"
        };

        private const string SlotPrefix = "PH_";

        /// <summary>
        /// Repaint of one material slot (<paramref name="slot"/> = Blender material name, e.g. <c>PH_orange</c>) of a
        /// model (<paramref name="model"/> = FBX name). False for every model and slot outside the scheme.
        /// </summary>
        public static bool TryPaint(string model, string slot, out Paint paint)
        {
            paint = default;
            if (model == null || slot == null || !ToolModels.Contains(model) || !slot.StartsWith(SlotPrefix)) return false;
            // Unity appends " (Instance)" or import suffixes only to copies; the imported slots carry the plain name.
            string key = slot.Substring(SlotPrefix.Length);
            return Exceptions.TryGetValue((model, key), out paint) || ToolKit.TryGetValue(key, out paint);
        }

        private static readonly int TintId = Shader.PropertyToID("_Tint"), GlowId = Shader.PropertyToID("_Glow");
        private static readonly Dictionary<(Color32 source, Color32 target, bool glow), Material> Variants =
            new Dictionary<(Color32, Color32, bool), Material>();

        /// <summary>
        /// Material for one slot of a spawned model: the repainted variant of the plain finish (or of the glow material
        /// for glow slots), otherwise <paramref name="fallback"/>. A finish that is not the plain field finish (build
        /// ghosts, holograms, icon bakes with their own tint) is kept, so previews keep their look.
        /// Variants are shared, created once and live for the session, like <see cref="ModelLibrary.Glow"/>.
        /// </summary>
        public static Material Finish(string model, Material slot, Material fallback, bool glow)
        {
            if (!slot || !fallback || !TryPaint(model, slot.name, out var paint) || !IsPlain(fallback, glow)) return fallback;
            var key = (paint.Source, paint.Target, glow);
            if (Variants.TryGetValue(key, out var variant) && variant) return variant;
            variant = new Material(fallback.shader) { name = (glow ? "FieldGlow " : "FieldFinish ") + slot.name + " (Stahlflut)", enableInstancing = true };
            variant.SetColor(TintId, paint.Tint);
            variant.SetFloat(GlowId, glow ? ModelLibrary.GlowStrength : 0);
            Variants[key] = variant;
            return variant;
        }

        private static bool IsPlain(Material finish, bool glow)
        {
            if (!finish.shader || finish.shader.name != "Planet Harvest/Field Finish") return false;
            if (finish.GetColor(TintId) != Color.white) return false;
            return glow || finish.GetFloat(GlowId) == 0;
        }

        private static Color32 Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
