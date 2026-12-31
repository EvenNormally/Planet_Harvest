using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>The colour schemes for the player's equipment (setting "Gebäudefarben"; stored in settings.json, append only).</summary>
    public enum BuildingColours
    {
        /// <summary>The works colours: the role colours of the look itself (<see cref="ShaderLookSettings"/>, group "Material").</summary>
        Works = 0,
        Desert = 1,
        Polar = 2,
        Forest = 3,
        Graphite = 4,
        RustRed = 5,
        // Earned (Progression/Rewards): locked in the settings until the achievement is there.
        /// <summary>For half of the planet.</summary>
        Halfway = 6,
        /// <summary>For every find on the seabed.</summary>
        SeaFloor = 7,
        /// <summary>For the finale.</summary>
        Heart = 8
    }

    /// <summary>
    /// The predefined palettes behind <see cref="BuildingColours"/>: each one fills every role of
    /// <see cref="IndustrialPalette.Roles"/>, the rules in <see cref="IndustrialPalette.Map"/> do the rest. Steel is the
    /// main body, Iron the dark parts, Paint the second colour (petrol parts), Warn the signal colour (orange and yellow
    /// parts). Signal colours stay warm and apart from the second colour, because senders, receivers and hazard stripes
    /// are told apart by them. Functional colours (water, sorter, status) are never repainted.
    /// <para>Local to this player: never saved with an expedition, never sent to the crew.</para>
    /// </summary>
    public static class BuildingPalette
    {
        public const BuildingColours Default = BuildingColours.Works;

        /// <summary>In the order of the enum. The body of a coloured palette is mostly painted; the works body is bare metal.</summary>
        private static readonly IndustrialPalette.Roles[] Table =
        {
            IndustrialPalette.Roles.Of(ShaderLookSettings.VariantB()),
            // Desert: sand, umber, olive, burnt orange.
            Paint(0xB79E74, 0x4A3E32, 0x6C7048, 0xC8602A, 0x7A4524),
            // Polar: ice white, slate, glacier blue, rescue orange.
            Paint(0xC9D1D6, 0x35424F, 0x3F78A6, 0xD8662E, 0x70492F),
            // Forest: moss green, dark fir, lichen, amber.
            Paint(0x5E7856, 0x29332B, 0xA3A27A, 0xD69A34, 0x6B4124),
            // Graphite: anthracite, near black, cool light grey, bright orange signals.
            Paint(0x4C5057, 0x1F2125, 0x87919B, 0xE8741E, 0x5E3822),
            // Rust red: oxide red, dark brown, cream, ochre.
            Paint(0x964835, 0x33292A, 0xC2B08F, 0xD9A53A, 0x5A2A17),
            // Halfway: dusk violet, night, sand, amber.
            Paint(0x6F5B8E, 0x2A2533, 0xC9BFA8, 0xE2902C, 0x5C3A28),
            // Sea floor: deep teal, abyss, coral, lantern orange.
            Paint(0x2F6F73, 0x16292E, 0xD9B7A6, 0xF0A23A, 0x5A3620),
            // Planet heart: old gold, basalt, garnet, glowing red-orange.
            Paint(0xC79A3E, 0x2B2326, 0x7A2E3E, 0xE04A1E, 0x5B2E1A)
        };

        private static readonly string[] Keys =
        {
            "settings.coloursWorks", "settings.coloursDesert", "settings.coloursPolar",
            "settings.coloursForest", "settings.coloursGraphite", "settings.coloursRustRed",
            "settings.coloursHalfway", "settings.coloursSeaFloor", "settings.coloursHeart"
        };

        public static int Count => Table.Length;

        /// <summary>Localization key of a palette's name.</summary>
        public static string NameKey(BuildingColours colours) => Keys[(int)Sanitize(colours)];

        /// <summary>The role colours of a palette. The works colours follow the look, so its colour sliders keep working.</summary>
        public static IndustrialPalette.Roles RolesOf(BuildingColours colours, ShaderLookSettings look)
        {
            colours = Sanitize(colours);
            return colours == BuildingColours.Works ? IndustrialPalette.Roles.Of(look) : Table[(int)colours];
        }

        /// <summary>A stored value as a valid choice (unknown values become the default).</summary>
        public static BuildingColours Sanitize(BuildingColours colours) =>
            (int)colours >= 0 && (int)colours < Count ? colours : Default;

        /// <summary>Next palette in the given direction, wrapping around.</summary>
        public static BuildingColours Step(BuildingColours colours, int direction) =>
            (BuildingColours)(((int)Sanitize(colours) + (direction < 0 ? Count - 1 : 1)) % Count);

        private static BuildingColours current = Default;

        /// <summary>
        /// The player's choice (set by the settings panel). All equipment shares one material that reads one table, so a
        /// change repaints everything standing and everything built later at once.
        /// </summary>
        public static BuildingColours Current
        {
            get => current;
            set
            {
                value = Sanitize(value);
                if (current == value) return;
                current = value;
                if (Application.isPlaying) ShaderLook.PushBuildings();
            }
        }

        /// <summary>What is drawn: outside play mode always the works colours, so baked icons never take a player's choice.</summary>
        public static BuildingColours Shown => Application.isPlaying ? current : Default;

        // Without a domain reload on entering play mode the value would outlive the session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => current = Default;

        /// <summary>Paint left on the light body parts of the coloured palettes: chips at the edges, closed on the faces.</summary>
        public const float BodyCover = .9f;

        private static IndustrialPalette.Roles Paint(int body, int dark, int second, int signal, int rust) =>
            new IndustrialPalette.Roles(Rgb(body), Rgb(dark), Rgb(second), Rgb(signal), Rgb(rust), BodyCover);

        private static Color Rgb(int hex) => new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f);
    }
}
