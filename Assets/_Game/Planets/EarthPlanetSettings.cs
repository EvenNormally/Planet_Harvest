using UnityEngine;

namespace PlanetHarvest.Planets
{
    [CreateAssetMenu(menuName = "Planet Harvest/Erdähnlicher Planet")]
    public sealed class EarthPlanetSettings : ScriptableObject
    {
        [SerializeField] private string planetId = "earth-starter";
        [SerializeField] private int seed = 7219;
        [SerializeField, Range(26, 400)] private int radius = 150;
        [SerializeField, Range(0, 16)] private float hillHeight = 10;
        [SerializeField, Range(1, 12)] private float hillFrequency = 6;
        [SerializeField, Range(2.3f, 3.5f)] private float tunnelRadius = 2.8f;
        [SerializeField, Range(8, 14)] private float caveDepth = 10;
        [SerializeField, Range(1, 4)] private float soilDepth = 2.5f;
        [SerializeField, Range(5, 10)] private float minimumOreDepth = 7;
        [SerializeField, Range(0.05f, 0.5f)] private float oreClusterChance = 0.28f;
        /// <summary>
        /// The baked base world (written by "Planet Harvest/Welt/Küstenplanet neu backen"). When set, the planet is this
        /// fixed world for everyone; seed and radius above are then the bake parameters.
        /// </summary>
        [SerializeField] private TextAsset bakedWorld;

        [SerializeField, Range(8, 24)] private int chunkCells = 16;
        public int ChunkCells => Mathf.Clamp(chunkCells, 8, 24);

        public string PlanetId => planetId;
        public int Seed => seed;
        public int Radius => radius;
        public TextAsset BakedWorldAsset => bakedWorld;

        private static TextAsset cachedAsset;
        private static BakedWorld cachedWorld;

        /// <summary>The parsed baked world (shared, immutable), or null for a procedural planet.</summary>
        public BakedWorld LoadBakedWorld()
        {
            if (!bakedWorld) return null;
            if (cachedAsset != bakedWorld || cachedWorld == null)
            {
                cachedWorld = BakedWorld.Read(bakedWorld.bytes);
                cachedAsset = bakedWorld;
            }
            return cachedWorld;
        }

        public EarthPlanetField CreateField()
        {
            var world = LoadBakedWorld();
            if (world != null) return new EarthPlanetField(world);
            return new EarthPlanetField(seed, radius, hillHeight, hillFrequency, tunnelRadius, caveDepth, soilDepth,
                minimumOreDepth, oreClusterChance);
        }

        /// <summary>Forgets the parsed world (after a re-bake rewrote the asset's bytes).</summary>
        public static void ClearCache()
        {
            cachedAsset = null;
            cachedWorld = null;
        }

        /// <summary>Editor bake: assigns the freshly written world asset.</summary>
        public void AssignBakedWorld(TextAsset asset)
        {
            bakedWorld = asset;
            cachedAsset = null;
            cachedWorld = null;
        }
    }
}
