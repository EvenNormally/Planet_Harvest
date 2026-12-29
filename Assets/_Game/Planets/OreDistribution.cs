using PlanetHarvest.Mining;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Ore provinces (ENTSCHEIDUNGEN.md #257): how often each ore occurs per surface biome and geological layer. Pure
    /// tables, read by <see cref="EarthPlanetField"/> when it decides the material of a deposit and by the prospecting
    /// hints (<see cref="Progression.OreGuide"/>), so what the game tells the player is exactly what the generator does.
    /// The biome of a deposit is the biome of the surface above its centre; the layer is the depth band of
    /// <see cref="StrataProfile"/>. Minimum depths stay fixed (iron from the ore depth, titanium 28 m, gold 42 m, alien
    /// alloy 55 m). The factors average about 1 over the biomes, so the planet holds as much ore as before; only where it
    /// lies changes. Changing a value changes the material of untouched cells: raise <see cref="Version"/> (world key).
    /// </summary>
    public static class OreDistribution
    {
        /// <summary>Part of the world key: saves of another ore layout are refused instead of failing the balance.</summary>
        public const int Version = 3;

        /// <summary>Ore layout plants and seabed finds were scattered with; stays, so that new ore never moves them (#563).</summary>
        private const string ScatterSuffix = "/erz2";

        /// <summary>
        /// Seed key of everything that is scattered by the world key but has nothing to do with ore: the key with the
        /// ore layout of its time, whatever <see cref="Version"/> says.
        /// </summary>
        public static string ScatterKey(string worldKey) => BaseOf(worldKey) + ScatterSuffix;

        /// <summary>Appended to the world key (<c>VoxelPlanet.WorldKey</c>).</summary>
        public static readonly string KeySuffix = "/erz" + Version;

        /// <summary>A world key without its ore-layout suffix (keys from before #257 have none).</summary>
        public static string BaseOf(string worldKey)
        {
            if (string.IsNullOrEmpty(worldKey)) return worldKey;
            int at = worldKey.LastIndexOf("/erz", System.StringComparison.Ordinal);
            if (at < 0) return worldKey;
            for (int i = at + 4; i < worldKey.Length; i++) if (worldKey[i] < '0' || worldKey[i] > '9') return worldKey;
            return at + 4 < worldKey.Length ? worldKey.Substring(0, at) : worldKey;
        }

        /// <summary>True when two world keys name the same planet base but another ore layout.</summary>
        public static bool OnlyOresDiffer(string a, string b) => a != null && b != null && a != b && BaseOf(a) == BaseOf(b);

        /// <summary>Ores the tables know, in column order.</summary>
        public static readonly MaterialId[] Ores =
        {
            MaterialId.CopperOre, MaterialId.IronOre, MaterialId.Quartz, MaterialId.Crystal,
            MaterialId.Titanium, MaterialId.Gold, MaterialId.AlienAlloy
        };

        private const int Copper = 0, Iron = 1, Quartz = 2, Crystal = 3, Titanium = 4, Gold = 5, Alien = 6;
        private const int BiomeCount = SurfaceBiomes.Count;

        /// <summary>
        /// Multiplier per biome (rows in <see cref="SurfaceBiome"/> order) and ore (columns as <see cref="Ores"/>).
        /// Meadow balanced with a little more copper; highland and rock fields iron and titanium; mushroom forest copper;
        /// shore (sea floor) copper and quartz sand; crystal steppe quartz and crystal; glow marsh copper, gold and some
        /// alien alloy; tentacle jungle alien alloy and titanium; spore fields gold; the primeval forest covers the largest
        /// area and stays balanced like the meadow it replaced, so the planet keeps its amount of every ore.
        /// </summary>
        private static readonly float[,] Factor =
        {
            //            Cu    Fe    Qz    Cr    Ti    Au    Alien
            /* Meadow  */ { 1.3f, 1.0f, 0.9f, 0.4f, 1.0f, 0.9f, 0.8f },
            /* Highland*/ { 0.6f, 1.7f, 0.8f, 0.5f, 1.7f, 1.2f, 0.7f },
            /* Mushroom*/ { 1.9f, 0.7f, 0.6f, 0.4f, 0.6f, 0.8f, 1.0f },
            /* Rocks   */ { 0.8f, 1.5f, 1.3f, 0.6f, 1.4f, 1.0f, 0.7f },
            /* Shore   */ { 1.4f, 0.6f, 1.6f, 0.3f, 0.6f, 0.7f, 0.6f },
            /* Crystal */ { 0.6f, 0.6f, 2.2f, 6.0f, 0.9f, 0.8f, 1.2f },
            /* Glow    */ { 1.4f, 0.8f, 0.7f, 1.0f, 0.8f, 1.8f, 1.4f },
            /* Tentacle*/ { 0.8f, 1.0f, 0.7f, 1.0f, 1.5f, 0.9f, 2.6f },
            /* Spore   */ { 0.9f, 0.9f, 0.7f, 1.0f, 0.9f, 2.3f, 1.3f },
            /* Forest  */ { 1.2f, 1.1f, 0.9f, 0.6f, 1.0f, 0.9f, 1.0f },
        };

        /// <summary>How often a deposit forms at all (multiplies the deposit chance; average about 1).</summary>
        private static readonly float[] Richness = { 1.0f, 1.25f, 1.0f, 1.35f, 0.8f, 1.1f, 0.9f, 1.1f, 1.0f, 1.0f };

        /// <summary>Highest <see cref="Richness"/>: the generator rejects cells above it before it looks up the biome.</summary>
        public const float MaxRichness = 1.35f;

        /// <summary>
        /// Base share of the vein minerals per layer (rows: Topsoil, Sediment, Basalt, Deep; columns copper, iron,
        /// quartz, crystal). Copper near the surface, iron in the basalt, quartz throughout, a little crystal below the
        /// sediment top. Iron never forms in the topsoil pockets (it starts at the ore depth).
        /// </summary>
        private static readonly float[,] Layer =
        {
            //             Cu     Fe     Qz     Cr
            /* Topsoil */ { 1.00f, 0.00f, 0.35f, 0.00f },
            /* Sediment*/ { 0.45f, 0.25f, 0.30f, 0.03f },
            /* Basalt  */ { 0.22f, 0.55f, 0.23f, 0.03f },
            /* Deep    */ { 0.12f, 0.60f, 0.28f, 0.03f },
        };

        private static int Row(SurfaceBiome biome) => (int)biome < BiomeCount ? (int)biome : 0;

        private static int Column(MaterialId ore)
        {
            for (int i = 0; i < Ores.Length; i++) if (Ores[i] == ore) return i;
            return -1;
        }

        private static int LayerRow(Stratum layer) => layer switch
        {
            Stratum.Topsoil => 0,
            Stratum.Sediment => 1,
            Stratum.Basalt => 2,
            _ => 3
        };

        /// <summary>Deposit-chance multiplier of a biome.</summary>
        public static float RichnessOf(SurfaceBiome biome) => Richness[Row(biome)];

        /// <summary>Multiplier of an ore in a biome (1 for materials the table does not know).</summary>
        public static float FactorOf(SurfaceBiome biome, MaterialId ore)
        {
            int column = Column(ore);
            return column < 0 ? 1 : Factor[Row(biome), column];
        }

        /// <summary>
        /// Vein mineral of a deposit from a roll in [0, 1): copper, iron, quartz or crystal, weighted by layer and biome.
        /// Allocation-free (called by the generator for every deposit cell).
        /// </summary>
        public static MaterialId VeinMineral(SurfaceBiome biome, Stratum layer, float roll)
        {
            int b = Row(biome), l = LayerRow(layer);
            float cu = Layer[l, 0] * Factor[b, Copper], fe = Layer[l, 1] * Factor[b, Iron];
            float qz = Layer[l, 2] * Factor[b, Quartz], cr = Layer[l, 3] * Factor[b, Crystal];
            float pick = roll * (cu + fe + qz + cr);
            if (pick < cu) return MaterialId.CopperOre;
            if (pick < cu + fe) return MaterialId.IronOre;
            if (pick < cu + fe + qz) return MaterialId.Quartz;
            return MaterialId.Crystal;
        }

        /// <summary>Share (0..1) of a vein mineral among the deposits of a layer and biome (hints and tests).</summary>
        public static float VeinShare(SurfaceBiome biome, Stratum layer, MaterialId ore)
        {
            int b = Row(biome), l = LayerRow(layer);
            float total = 0, own = 0;
            for (int c = 0; c < 4; c++)
            {
                float w = Layer[l, c] * Factor[b, c];
                total += w;
                if (Ores[c] == ore) own = w;
            }
            return total > 0 ? own / total : 0;
        }

        /// <summary>
        /// Relative abundance of an ore in a biome (richness times its factor), the ranking the hints use.
        /// </summary>
        public static float Abundance(SurfaceBiome biome, MaterialId ore) => RichnessOf(biome) * FactorOf(biome, ore);

        /// <summary>
        /// The biomes where an ore is most abundant, best first, written into <paramref name="buffer"/>; returns the
        /// count (at most the buffer length). Biomes of equal abundance keep their enum order. Allocation-free.
        /// </summary>
        public static int BestBiomes(MaterialId ore, SurfaceBiome[] buffer)
        {
            if (buffer == null || buffer.Length == 0) return 0;
            int count = 0;
            for (int b = 0; b < BiomeCount; b++)
            {
                var biome = (SurfaceBiome)b;
                float value = Abundance(biome, ore);
                int at = count < buffer.Length ? count : buffer.Length;
                while (at > 0 && Abundance(buffer[at - 1], ore) < value) at--;
                if (at >= buffer.Length) continue;
                for (int k = System.Math.Min(count, buffer.Length - 1); k > at; k--) buffer[k] = buffer[k - 1];
                buffer[at] = biome;
                if (count < buffer.Length) count++;
            }
            return count;
        }
    }
}
