using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Pictures based on the game's own models. PaintedIcons imports the artwork listed in Icons.tsv (#643),
    /// IconBaker renders the other sprites (#482). One per material, hand tool, vehicle and build plan entry
    /// (building catalogue, beam licence, construction kit), the scanner, the dynamite stick and the build plan itself
    /// (a sheet with a pen). Next to them one silhouette per value of <see cref="Icon"/>, from which
    /// <see cref="IconKit"/> draws its one-colour symbols. HUD, hotbar, inventory, shop and build panel use the same
    /// sprites; a missing sprite falls back to the flat <see cref="IconKit"/> shape.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Icon-Bibliothek")]
    public sealed class IconLibrary : ScriptableObject
    {
        [Tooltip("Indiziert mit MaterialId.")]
        [SerializeField] private Sprite[] materials = new Sprite[HarvestInventory.MaterialSlots];
        [Tooltip("Indiziert mit MiningTool.")]
        [SerializeField] private Sprite[] tools = new Sprite[MiningTools.Count];
        [SerializeField] private Sprite scanner, blueprint, dynamite;
        [SerializeField] private DeviceArtLibrary devices;
        public DeviceArtLibrary Devices => devices;
        [Tooltip("Einträge des Bauplans (Gebäudekatalog, Lizenz, Bausatz): Kennung je Bild, parallel zu buildSprites.")]
        [SerializeField] private string[] buildIds = Array.Empty<string>();
        [SerializeField] private Sprite[] buildSprites = Array.Empty<Sprite>();
        [Tooltip("Indiziert mit VehicleKind. Das Menü „Gemalte Icons übernehmen“ aktualisiert die Bilder.")]
        [SerializeField] private Sprite[] vehicles = Array.Empty<Sprite>();
        [Tooltip("Umrisse aller Symbole mit dem Namen des Icon-Werts je Bild, parallel zu glyphSprites.")]
        [SerializeField] private string[] glyphNames = Array.Empty<string>();
        [SerializeField] private Sprite[] glyphSprites = Array.Empty<Sprite>();
        [NonSerialized] private System.Collections.Generic.Dictionary<Icon, Sprite> glyphs;

        public Sprite Material(MaterialId material) => (int)material < materials.Length ? materials[(int)material] : null;
        public Sprite Tool(MiningTool tool) => (int)tool < tools.Length ? tools[(int)tool] : null;
        public Sprite Scanner => scanner;
        /// <summary>The build plan of key 7: a sheet with a pen.</summary>
        public Sprite Blueprint => blueprint;
        public Sprite Dynamite => dynamite;

        /// <summary>Three-quarter view of a vehicle for the workshop cards, or null when missing.</summary>
        public Sprite Vehicle(Vehicles.VehicleKind kind) => vehicles != null && (uint)kind < (uint)vehicles.Length ? vehicles[(int)kind] : null;

        /// <summary>Picture of a build plan entry (catalogue id, "beam", construction part id), or null. No allocation.</summary>
        public Sprite Build(string id)
        {
            if (string.IsNullOrEmpty(id) || buildIds == null || buildSprites == null) return null;
            int count = Mathf.Min(buildIds.Length, buildSprites.Length);
            for (int i = 0; i < count; i++)
                if (string.Equals(buildIds[i], id, StringComparison.Ordinal)) return buildSprites[i];
            return null;
        }

        /// <summary>Number of build pictures (tests).</summary>
        public int BuildCount => buildIds != null && buildSprites != null ? Mathf.Min(buildIds.Length, buildSprites.Length) : 0;

        /// <summary>
        /// Silhouette of a symbol (96 px, readable: red shade, green outline, alpha body), or null:
        /// then <see cref="IconKit"/> draws its flat shape. Stored by the name of the value, so the order of
        /// <see cref="Icon"/> may change.
        /// </summary>
        public Sprite Glyph(Icon icon)
        {
            if (glyphs == null)
            {
                glyphs = new System.Collections.Generic.Dictionary<Icon, Sprite>();
                int count = glyphNames != null && glyphSprites != null ? Mathf.Min(glyphNames.Length, glyphSprites.Length) : 0;
                for (int i = 0; i < count; i++)
                    if (glyphSprites[i] && Enum.TryParse(glyphNames[i], out Icon value)) glyphs[value] = glyphSprites[i];
            }
            return glyphs.TryGetValue(icon, out var sprite) ? sprite : null;
        }

#if UNITY_EDITOR
        public void AssignDevices(DeviceArtLibrary library) => devices = library;

        /// <summary>Editor: assigns the material and equipment sprites.</summary>
        public void Assign(Sprite[] materialSprites, Sprite[] toolSprites, Sprite scannerSprite, Sprite blueprintSprite, Sprite dynamiteSprite)
        {
            materials = materialSprites;
            tools = toolSprites;
            scanner = scannerSprite;
            blueprint = blueprintSprite;
            dynamite = dynamiteSprite;
        }

        /// <summary>Editor: assigns the build plan pictures; both arrays have the same length.</summary>
        public void AssignBuild(string[] ids, Sprite[] sprites)
        {
            if (ids == null || sprites == null || ids.Length != sprites.Length)
                throw new ArgumentException("Bauplan-Bilder: Kennungen und Bilder passen nicht zusammen.");
            buildIds = ids;
            buildSprites = sprites;
        }

        /// <summary>Editor: assigns the vehicle pictures, indexed by VehicleKind.</summary>
        public void AssignVehicles(Sprite[] sprites) => vehicles = sprites ?? Array.Empty<Sprite>();

        /// <summary>Editor: assigns the silhouettes; both arrays have the same length.</summary>
        public void AssignGlyphs(string[] names, Sprite[] sprites)
        {
            if (names == null || sprites == null || names.Length != sprites.Length)
                throw new ArgumentException("Umrisse: Namen und Bilder passen nicht zusammen.");
            glyphNames = names;
            glyphSprites = sprites;
            glyphs = null;
        }
#endif
    }

    /// <summary>Icon lookup with fallbacks; the library comes from the model library of the elevator.</summary>
    public static class GameIcons
    {
        private static IconLibrary library;

        public static IconLibrary Library
        {
            get => library;
            set
            {
                if (library == value) return;
                library = value;
                // Symbols drawn before the library arrived used the flat shapes.
                IconKit.Clear();
            }
        }

        public static Sprite Material(MaterialId material)
        {
            var sprite = Library ? Library.Material(material) : null;
            return sprite ? sprite : IconKit.Get(Icon.Gem, IconKit.MaterialColor(material));
        }

        public static Sprite Tool(MiningTool tool)
        {
            var sprite = Library ? Library.Tool(tool) : null;
            return sprite ? sprite : IconKit.Get(Symbol(tool));
        }

        /// <summary>One-colour symbol of a hand tool.</summary>
        public static Icon Symbol(MiningTool tool) => tool switch
        {
            MiningTool.ProspectingPick => Icon.Laser, MiningTool.Drill => Icon.Glove, MiningTool.SuctionTrunk => Icon.Trunk,
            MiningTool.PlasmaDrill => Icon.Plasma, MiningTool.TwinRotorDrill => Icon.Rotor,
            MiningTool.ResonanceFork => Icon.Fork, MiningTool.PlasmaLash => Icon.Lash, MiningTool.GravityGrapple => Icon.Grapple,
            MiningTool.PhaseSplitter => Icon.Splitter, MiningTool.NaniteSwarm => Icon.Swarm,
            MiningTool.SingularityLauncher => Icon.Singularity, _ => Icon.Drill
        };

        /// <summary>One-colour symbol of a vehicle: each has its own.</summary>
        public static Icon Symbol(Vehicles.VehicleKind kind) => kind switch
        {
            Vehicles.VehicleKind.HoverBike => Icon.Bike, Vehicles.VehicleKind.GiantDrill => Icon.Borer,
            Vehicles.VehicleKind.BucketWheel => Icon.Excavator, Vehicles.VehicleKind.DriftCollector => Icon.Collector,
            Vehicles.VehicleKind.CrystalCrawler => Icon.Crawler, Vehicles.VehicleKind.Leviathan => Icon.Leviathan,
            _ => Icon.Hauler
        };

        public static Sprite Scanner => Library && Library.Scanner ? Library.Scanner : IconKit.Get(Icon.ActScan);

        /// <summary>The build plan (key 7, the plans tab): a sheet with a pen (#483).</summary>
        public static Sprite Blueprint => Library && Library.Blueprint ? Library.Blueprint : IconKit.Get(Icon.Blueprint);

        public static Sprite Dynamite => Library && Library.Dynamite ? Library.Dynamite : IconKit.Get(Icon.Dynamite);

        /// <summary>Picture of a vehicle from its model, or null: the caller falls back to its flat symbol.</summary>
        public static Sprite Vehicle(Vehicles.VehicleKind kind) => Library ? Library.Vehicle(kind) : null;

        /// <summary>Picture of a vehicle from its model; without one its own symbol. Never null.</summary>
        public static Sprite VehiclePicture(Vehicles.VehicleKind kind)
        {
            var sprite = Vehicle(kind);
            return sprite ? sprite : IconKit.Get(Symbol(kind));
        }

        public static Sprite Building(BuildChoice choice, bool hopperBuilt) =>
            Build(choice == BuildChoice.Robot ? "robot" : hopperBuilt ? "mast" : "hopper");

        /// <summary>
        /// Picture of a build plan entry (build panel cards, hotbar pins): the three-quarter view; without one a flat
        /// symbol of its kind. Never null.
        /// </summary>
        public static Sprite Build(string id)
        {
            var sprite = Library ? Library.Build(id) : null;
            if (sprite) return sprite;
            switch (id)
            {
                case "hopper":
                case "waterbeam":
                case "route":
                case "mast":
                case "hovernode":
                case "beam": return IconKit.Get(Icon.ActFlow, UiKit.Cyan);
                case "robot":
                case "sweeper":
                case "giant": return IconKit.Get(Icon.Robot);
                case "teleporter": return IconKit.Get(Icon.Teleport);
                default: return IconKit.Get(Icon.Building);
            }
        }

        public static Sprite Entry(HotbarEntry entry, bool hopperBuilt) => entry.Kind switch
        {
            HotbarKind.Tool => Tool(entry.Tool),
            HotbarKind.Scanner => Scanner,
            HotbarKind.BuildTool => Blueprint,
            HotbarKind.Consumable => Dynamite,
            _ => Building(entry.Building, hopperBuilt)
        };
    }
}
