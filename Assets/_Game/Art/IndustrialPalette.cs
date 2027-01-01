using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Colour scheme of the industrial equipment (ENTSCHEIDUNGEN #275–#277): mostly bare and dark steel and cast iron,
    /// paint only as faded remnants and warning colours, worn down by the shader <c>Planet Harvest/Field Finish Worn</c>.
    /// <para>The models carry their colours as vertex colours, mostly many colours in one material slot (buildings, the
    /// space elevator, vehicles, robots). A slot tint cannot repaint those, so the worn shader looks every vertex colour up
    /// in a small 3D table (<see cref="Lut"/>): source colour (sRGB) → target colour and how much paint is left on it.
    /// The table is built from rules (<see cref="Map"/>), not from a list of colours, so a new export with new colours
    /// still gets a sensible metal or paint. Glass, crystal, wood, rubber and glowing slots keep their colours.</para>
    /// Pure rules plus a material and texture cache; <see cref="ModelLibrary.Spawn(GameObject, Transform, Material, bool)"/>
    /// hands the worn material to every industrial model.
    /// </summary>
    public static class IndustrialPalette
    {
        /// <summary>The five role colours (sRGB) the rules mix from; set in the shader panel, group "Material".</summary>
        public readonly struct Roles
        {
            public readonly Color Steel, Iron, Paint, Warn, Rust;
            /// <summary>Paint on the light metal parts: 0 = bare steel (the works look), more = a painted body (<see cref="BuildingPalette"/>).</summary>
            public readonly float Body;

            public Roles(Color steel, Color iron, Color paint, Color warn, Color rust, float body = 0)
            {
                Steel = steel; Iron = iron; Paint = paint; Warn = warn; Rust = rust; Body = body;
            }

            public static Roles Of(ShaderLookSettings look) =>
                new Roles(look.steelColor, look.ironColor, look.paintColor, look.warnColor, look.rustColor);

            public bool Same(Roles other) => Body == other.Body &&
                (Vector4)Steel == (Vector4)other.Steel && (Vector4)Iron == (Vector4)other.Iron &&
                (Vector4)Paint == (Vector4)other.Paint && (Vector4)Warn == (Vector4)other.Warn && (Vector4)Rust == (Vector4)other.Rust;
        }

        /// <summary>Paint left on a warning colour (orange, yellow), a petrol colour and any other colour.</summary>
        public const float WarnCover = .5f, PaintCover = .55f, OtherCover = .7f;

        /// <summary>
        /// The rule for one baked colour: rgb = the colour the part shows where its paint is still on (for bare metal:
        /// the metal itself), a = how much paint is left before wear (0 = bare metal, 1 = fully painted). All sRGB.
        /// <list type="bullet">
        /// <item>Greys, creams, ivory and dark blue-greys become metal: dark ones cast iron, light ones steel, by brightness.</item>
        /// <item>Orange and yellow become faded warning paint, teal and petrol faded petrol paint, every other strong
        /// colour (blue water, violet, green, red status codes) keeps its hue, faded and darker, so it stays readable.</item>
        /// </list>
        /// Brightness steps inside a family (orange / dark orange) are kept.
        /// </summary>
        public static Color Map(Color source, Roles roles)
        {
            Color.RGBToHSV(source, out float h, out float s, out float v);
            float luma = source.r * .3f + source.g * .59f + source.b * .11f;

            // Metal by brightness: cast iron for the dark, steel for the light, a slight polish for near white.
            float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, .8f, luma));
            Color metal = Color.Lerp(roles.Iron, roles.Steel, t) * Mathf.Lerp(1, 1.06f, Mathf.InverseLerp(.78f, .95f, luma));
            metal *= Mathf.Lerp(.85f, 1, Mathf.InverseLerp(0, .2f, luma));

            // How strongly coloured: saturated and not too dark. Dark blue-greys (#2B3D45) count as metal.
            float paintiness = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.36f, .55f, s)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.1f, .22f, s * v));
            // A painted body covers the light parts; the dark ones stay cast iron.
            // Mid tones count as body too: with less paint on them they would chip down to the grey works steel and wash
            // the chosen palette out (the works colours have no body paint, so nothing changes for them).
            float body = roles.Body * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.2f, .34f, luma));
            if (paintiness <= 0) return new Color(Clamp(metal.r), Clamp(metal.g), Clamp(metal.b), body);

            // Faded own hue, then pulled towards a role colour by hue.
            Color faded = Color.HSVToRGB(h, s * .55f, v * .8f);
            float warm = Band(h, .045f, .17f, .03f);       // orange .. yellow
            float petrol = Band(h, .4f, .54f, .04f);       // teal .. cyan
            Color role = warm >= petrol ? roles.Warn : roles.Paint;
            float pull = Mathf.Max(warm, petrol);
            Color paint = Color.Lerp(faded, role, pull * .85f);
            // Keep the brightness step of the family (role colours stand for the bright member, v ~ 0.9).
            if (pull > 0) paint *= Mathf.Lerp(1, Mathf.Clamp(Mathf.Pow(v / .9f, .8f), .45f, 1.1f), pull);
            float cover = Mathf.Lerp(OtherCover, warm >= petrol ? WarnCover : PaintCover, pull);

            Color mixed = Color.Lerp(metal, paint, paintiness);
            return new Color(Clamp(mixed.r), Clamp(mixed.g), Clamp(mixed.b), Mathf.Lerp(body, cover, paintiness));
        }

        /// <summary>1 inside [from, to] of the hue circle, soft edges of <paramref name="soft"/>.</summary>
        private static float Band(float h, float from, float to, float soft)
        {
            float inner = Mathf.Min(Mathf.InverseLerp(from - soft, from, h), 1 - Mathf.InverseLerp(to, to + soft, h));
            return Mathf.SmoothStep(0, 1, Mathf.Clamp01(inner));
        }

        private static float Clamp(float x) => Mathf.Clamp01(x);

        /// <summary>Cells per edge of the 3D table.</summary>
        public const int LutSize = 32;

        /// <summary>
        /// The table for the shader: <see cref="LutSize"/>³ cells over the sRGB cube (cell centres at (i + .5) / size),
        /// rgb = target in linear space, a = paint left. Half floats keep the dark irons precise.
        /// </summary>
        public static Color[] BuildTable(Roles roles)
        {
            var cells = new Color[LutSize * LutSize * LutSize];
            for (int b = 0; b < LutSize; b++)
            for (int g = 0; g < LutSize; g++)
            for (int r = 0; r < LutSize; r++)
            {
                var source = new Color((r + .5f) / LutSize, (g + .5f) / LutSize, (b + .5f) / LutSize);
                Color mapped = Map(source, roles);
                Color linear = new Color(mapped.r, mapped.g, mapped.b).linear;
                cells[(b * LutSize + g) * LutSize + r] = new Color(linear.r, linear.g, linear.b, mapped.a);
            }
            return cells;
        }

        private static Texture3D lut, buildingLut;
        private static Roles lutRoles, buildingRoles;

        /// <summary>The shared table for these role colours; rebuilt only when they change (about 30k cells, once).</summary>
        public static Texture3D Lut(Roles roles) => Filled(ref lut, ref lutRoles, roles, "Technik-Farbtabelle");

        /// <summary>The second table: the player's palette for the buildings (<see cref="BuildingPalette"/>), beside the works colours.</summary>
        public static Texture3D BuildingLut(Roles roles) => Filled(ref buildingLut, ref buildingRoles, roles, "Gebäude-Farbtabelle");

        private static Texture3D Filled(ref Texture3D table, ref Roles filled, Roles roles, string name)
        {
            if (table && filled.Same(roles)) return table;
            if (!table)
                table = new Texture3D(LutSize, LutSize, LutSize, TextureFormat.RGBAHalf, false)
                {
                    name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave
                };
            table.SetPixels(BuildTable(roles));
            table.Apply(false);
            filled = roles;
            return table;
        }

        // ------------------------------------------------------------------------------------------- who is industrial

        /// <summary>Single models by FBX name (prefixes cover the families below).</summary>
        private static readonly HashSet<string> Models = new HashSet<string>
        {
            // Hand tools
            "HandDrill", "LaserPick", "DrillGlove", "SuctionTrunk", "PlasmaDrill", "TwinRotorDrill", "ResidueScanner",
            // Base equipment, masts, hoppers, pumps, robots
            "Workbench", "TractorMast", "BeamHopper", "DrillRobot", "Pump", "MaterialSorter", "PowerCell",
            "HoverNode", "HoverHopper", "RobotBox",
            // Big drills and machines
            "TunnelBorer", "LaserDrillTower", "SeismicHammer", "CoreDrillRig", "CrawlerExcavator", "BucketWheelDrill", "MegaDrillRing",
            // Transport and vehicles
            "SuctionTube_Straight", "SuctionTube_Bend", "SuctionTube_Inlet", "TowDrone", "GravitySling", "AntigravCart", "Rover",
            "HoverBike", "HoverHauler", "DrillTank", "MiningMech", "OrbitalHarvester",
            // Station
            "SpaceStation", "TeleportPad", "FoundationBlock"
        };

        /// <summary>Families by name prefix: grid buildings, machines, the construction kit, the orbital cannon.</summary>
        private static readonly string[] Prefixes = { "Building_", "Machine_", "Kit_", "OrbitalCannon_v1" };

        /// <summary>
        /// True for the industrial models that get the worn metal. Alien tech, material containers (their colour is the
        /// material), figures, plants, decoration and the coast towns keep the plain finish.
        /// </summary>
        public static bool IsIndustrial(string model)
        {
            if (string.IsNullOrEmpty(model)) return false;
            if (Models.Contains(model)) return true;
            foreach (var prefix in Prefixes)
                if (model.StartsWith(prefix, System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// Parts that show a colour of the game rather than of the model: status lamps (tinted per state), the space
        /// elevator's port tint and its see-through field keep the plain finish.
        /// </summary>
        public static bool KeepsPlainFinish(Renderer renderer, Material slot)
        {
            if (slot && (slot.name.StartsWith("SE_PortTint") || slot.name.StartsWith("SE_Field"))) return true;
            if (!renderer) return false;
            string name = renderer.name;
            foreach (var prefix in LampNames)
                if (name.StartsWith(prefix, System.StringComparison.Ordinal)) return true;
            return name.Contains("_Light");
        }

        /// <summary>Part names of lamps that the game tints per state (buildings, robots, robot box, elevator ports).</summary>
        private static readonly string[] LampNames = { "Statuslampe", "Statusleuchte", "Leuchte", "Lampe" };

        // ------------------------------------------------------------------------------------------- materials

        public const string WornShaderName = "Planet Harvest/Field Finish Worn";
        public const string PlainShaderName = "Planet Harvest/Field Finish";
        /// <summary>Paint of the orbital station (Station/SpaceStationHub): never the worn finish, which would turn its white into steel.</summary>
        public const string StationShaderName = "Planet Harvest/Field Finish Station";
        private static readonly int TintId = Shader.PropertyToID("_Tint"), GlowId = Shader.PropertyToID("_Glow");
        private static readonly int WearTileId = Shader.PropertyToID("_WearTile"), WorksPaintId = Shader.PropertyToID("_WorksPaint");
        private static Material worn, wornSmall;

        /// <summary>The hand tools: a few decimetres long, so their wear pattern is five times finer.</summary>
        private static readonly HashSet<string> HandTools = new HashSet<string>
            { "HandDrill", "LaserPick", "DrillGlove", "SuctionTrunk", "PlasmaDrill", "TwinRotorDrill", "ResidueScanner" };

        public const float HandToolTile = 5;

        /// <summary>
        /// The worn finish for a colour slot of an industrial model: one shared material for the session (like
        /// <see cref="ModelLibrary.Glow"/>). A finish that is not the plain field finish (build ghosts, holograms, icon bakes
        /// with their own tint) is kept, so previews keep their look.
        /// </summary>
        public static Material Finish(string model, Renderer renderer, Material slot, Material fallback)
        {
            if (!fallback || !IsIndustrial(model) || KeepsPlainFinish(renderer, slot) || !IsPlain(fallback)) return fallback;
            var shared = HandTools.Contains(model) ? WornSmall : Worn;
            return shared ? shared : fallback;
        }

        /// <summary>
        /// The shared worn material of the hand tools: finer pattern, and always in the works colours. They are no
        /// buildings, and their icons show those colours whatever palette the player picks (<see cref="BuildingPalette"/>).
        /// </summary>
        public static Material WornSmall
        {
            get
            {
                if (wornSmall) return wornSmall;
                if (!Worn) return null;
                wornSmall = new Material(Worn) { name = "FieldFinish Abgenutzt fein (Laufzeit)" };
                wornSmall.SetFloat(WearTileId, HandToolTile);
                wornSmall.SetFloat(WorksPaintId, 1);
                return wornSmall;
            }
        }

        /// <summary>The shared worn material (null when the shader is missing).</summary>
        public static Material Worn
        {
            get
            {
                if (worn) return worn;
                var shader = Resources.Load<Shader>("FieldFinishWorn");
                if (!shader) return null;
                worn = new Material(shader) { name = "FieldFinish Abgenutzt (Laufzeit)", enableInstancing = true };
                return worn;
            }
        }

        private static bool IsPlain(Material finish)
        {
            if (!finish.shader || finish.shader.name != PlainShaderName) return false;
            if (finish.GetColor(TintId) != Color.white) return false;
            return finish.GetFloat(GlowId) == 0;
        }
    }
}
