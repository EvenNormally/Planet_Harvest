using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Icons rendered from the game's own Blender models (Editor/IconBaker: same camera, light and outline for all),
    /// one per material, tool and building. HUD, hotbar, inventory and shipping menu use the same sprites; a missing
    /// sprite falls back to the flat <see cref="IconKit"/> shape.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Icon-Bibliothek")]
    public sealed class IconLibrary : ScriptableObject
    {
        [Tooltip("Indiziert mit MaterialId.")]
        [SerializeField] private Sprite[] materials = new Sprite[HarvestInventory.MaterialSlots];
        [Tooltip("Indiziert mit MiningTool.")]
        [SerializeField] private Sprite[] tools = new Sprite[6];
        [SerializeField] private Sprite scanner, hopper, mast, robot, pump;

        public Sprite Material(MaterialId material) => (int)material < materials.Length ? materials[(int)material] : null;
        public Sprite Tool(MiningTool tool) => (int)tool < tools.Length ? tools[(int)tool] : null;
        public Sprite Scanner => scanner;
        public Sprite Hopper => hopper;
        public Sprite Mast => mast;
        public Sprite Robot => robot;
        public Sprite Pump => pump;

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

        public static Sprite Building(BuildChoice choice, bool hopperBuilt)
        {
            Sprite sprite = null;
            if (Library) sprite = choice == BuildChoice.Robot ? Library.Robot : hopperBuilt ? Library.Mast : Library.Hopper;
            return sprite ? sprite : IconKit.Get(choice == BuildChoice.Robot ? Icon.Machine : Icon.Teleport);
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
