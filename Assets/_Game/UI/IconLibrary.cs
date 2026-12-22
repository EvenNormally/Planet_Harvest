using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Icons rendered from the game's own Blender models (Editor/IconBaker: same camera, light and outline for all),
    /// one per material, tool and building, plus one three-quarter view per build plan entry (building catalogue, beam
    /// licence and construction kit; built through the same model builders as the preview and the placed object).
    /// HUD, hotbar, inventory, shipping menu and build panel use the same sprites; a missing sprite falls back to the
    /// flat <see cref="IconKit"/> shape.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Icon-Bibliothek")]
    public sealed class IconLibrary : ScriptableObject
    {
        [Tooltip("Indiziert mit MaterialId.")]
        [SerializeField] private Sprite[] materials = new Sprite[HarvestInventory.MaterialSlots];
        [Tooltip("Indiziert mit MiningTool.")]
        [SerializeField] private Sprite[] tools = new Sprite[6];
        [SerializeField] private Sprite scanner, hopper, mast, robot, pump;
        [Tooltip("Einträge des Bauplans (Gebäudekatalog, Lizenz, Bausatz): Kennung je Bild, parallel zu buildSprites.")]
        [SerializeField] private string[] buildIds = Array.Empty<string>();
        [SerializeField] private Sprite[] buildSprites = Array.Empty<Sprite>();
        [Tooltip("Indiziert mit VehicleKind (Planet Harvest/Fahrzeug-Bilder backen).")]
        [SerializeField] private Sprite[] vehicles = Array.Empty<Sprite>();

        public Sprite Material(MaterialId material) => (int)material < materials.Length ? materials[(int)material] : null;
        public Sprite Tool(MiningTool tool) => (int)tool < tools.Length ? tools[(int)tool] : null;
        public Sprite Scanner => scanner;
        public Sprite Hopper => hopper;
        public Sprite Mast => mast;
        public Sprite Robot => robot;
        public Sprite Pump => pump;

        /// <summary>Baked three-quarter view of a vehicle (workshop cards), or null when none was baked.</summary>
        public Sprite Vehicle(Vehicles.VehicleKind kind) => vehicles != null && (uint)kind < (uint)vehicles.Length ? vehicles[(int)kind] : null;

        /// <summary>Baked picture of a build plan entry (catalogue id, "beam", construction part id), or null. No allocation.</summary>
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

#if UNITY_EDITOR
        /// <summary>Editor: assigns baked sprites (IconBaker).</summary>
        public void Assign(Sprite[] materialSprites, Sprite[] toolSprites, Sprite scannerSprite, Sprite hopperSprite, Sprite mastSprite,
            Sprite robotSprite, Sprite pumpSprite)
        {
            materials = materialSprites;
            tools = toolSprites;
            scanner = scannerSprite;
            hopper = hopperSprite;
            mast = mastSprite;
            robot = robotSprite;
            pump = pumpSprite;
        }

        /// <summary>Editor: assigns the baked build plan pictures (IconBaker); both arrays have the same length.</summary>
        public void AssignBuild(string[] ids, Sprite[] sprites)
        {
            if (ids == null || sprites == null || ids.Length != sprites.Length)
                throw new ArgumentException("Bauplan-Bilder: Kennungen und Bilder passen nicht zusammen.");
            buildIds = ids;
            buildSprites = sprites;
        }

        /// <summary>Editor: assigns the baked vehicle pictures (IconBaker), indexed by VehicleKind.</summary>
        public void AssignVehicles(Sprite[] sprites) => vehicles = sprites ?? Array.Empty<Sprite>();
#endif
    }

    /// <summary>Icon lookup with fallbacks; the library comes from the model library of the elevator.</summary>
    public static class GameIcons
    {
        public static IconLibrary Library { get; set; }

        public static Sprite Material(MaterialId material)
        {
            var sprite = Library ? Library.Material(material) : null;
            return sprite ? sprite : IconKit.Get(Icon.Gem, IconKit.MaterialColor(material));
        }

        public static Sprite Tool(MiningTool tool)
        {
            var sprite = Library ? Library.Tool(tool) : null;
            if (sprite) return sprite;
            return IconKit.Get(tool switch
            {
                MiningTool.ProspectingPick => Icon.Laser, MiningTool.Drill => Icon.Glove, MiningTool.SuctionTrunk => Icon.Trunk,
                MiningTool.PlasmaDrill => Icon.Plasma, MiningTool.TwinRotorDrill => Icon.Rotor,
                MiningTool.ResonanceFork => Icon.Fork, MiningTool.PlasmaLash => Icon.Lash, MiningTool.GravityGrapple => Icon.Grapple,
                MiningTool.PhaseSplitter => Icon.Splitter, MiningTool.NaniteSwarm => Icon.Swarm,
                MiningTool.SingularityLauncher => Icon.Singularity, _ => Icon.Drill
            });
        }

        public static Sprite Scanner => Library && Library.Scanner ? Library.Scanner : IconKit.Get(Icon.Radius);

        /// <summary>Picture of a vehicle from its model, or null: the caller falls back to its flat symbol.</summary>
        public static Sprite Vehicle(Vehicles.VehicleKind kind) => Library ? Library.Vehicle(kind) : null;

        public static Sprite Building(BuildChoice choice, bool hopperBuilt)
        {
            Sprite sprite = null;
            if (Library) sprite = choice == BuildChoice.Robot ? Library.Robot : hopperBuilt ? Library.Mast : Library.Hopper;
            return sprite ? sprite : IconKit.Get(choice == BuildChoice.Robot ? Icon.Machine : Icon.Teleport);
        }

        /// <summary>
        /// Picture of a build plan entry (build panel cards, hotbar pins): the baked three-quarter view; without one the
        /// older device icon (hopper, mast, robots, pump) or a flat symbol. Never null.
        /// </summary>
        public static Sprite Build(string id)
        {
            var sprite = Library ? Library.Build(id) : null;
            if (sprite) return sprite;
            switch (id)
            {
                case "hopper":
                case "waterbeam": return Building(BuildChoice.Beam, false);
                case "route":
                case "mast":
                case "beam": return Building(BuildChoice.Beam, true);
                case "robot":
                case "sweeper":
                case "giant": return Building(BuildChoice.Robot, false);
                case "pump": return Library && Library.Pump ? Library.Pump : IconKit.Get(Icon.Machine);
                case "teleporter": return IconKit.Get(Icon.Teleport);
                default: return IconKit.Get(Icon.Machine);
            }
        }

        public static Sprite Entry(HotbarEntry entry, bool hopperBuilt) => entry.Kind switch
        {
            HotbarKind.Tool => Tool(entry.Tool),
            HotbarKind.Scanner => Scanner,
            HotbarKind.BuildTool => IconKit.Get(Icon.Machine),
            HotbarKind.Consumable => IconKit.Get(Icon.Dynamite),
            _ => Building(entry.Building, hopperBuilt)
        };
    }
}
