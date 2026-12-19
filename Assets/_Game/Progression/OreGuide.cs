using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.UI;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Prospecting hints (ENTSCHEIDUNGEN.md #257): the game tells the player where an ore lies, built from the same
    /// tables the generator uses (<see cref="OreDistribution"/>), so a hint is never wrong. Three moments, no tutorial mode:
    /// the guidance tip when the current contract needs an ore the player never had (<see cref="Hint"/>), a toast when the
    /// player first enters a biome (<see cref="BiomeLine"/>) or reaches a deeper layer (<see cref="LayerLine"/>), and a
    /// toast the first time the player stands at a glowing ore sign (<see cref="SignLine"/>).
    /// </summary>
    public static class OreGuide
    {
        /// <summary>An ore counts as rich in a biome from this abundance (richness times factor) on.</summary>
        public const float RichAbundance = 1.45f;

        private static readonly SurfaceBiome[] best = new SurfaceBiome[2];
        private static readonly MaterialId[] rich = new MaterialId[3];
        private static MaterialId cachedOre = MaterialId.None;
        private static string cachedHint;
        private static int cachedRevision = -1;

        /// <summary>Localization key of the depth text of an ore (where to dig and what the sign looks like).</summary>
        public static string DepthKey(MaterialId ore) => "prospect.depth." + ore;

        /// <summary>True for the ores the hints know (vein, seam and pocket ores plus core material).</summary>
        public static bool Knows(MaterialId ore) => ore == MaterialId.CoreMaterial || System.Array.IndexOf(OreDistribution.Ores, ore) >= 0;

        /// <summary>
        /// "Iron ore: from 7 m, most in the basalt layer (13 m and deeper). Richest under highland and rock field." Cached
        /// per ore and language (the HUD asks every refresh).
        /// </summary>
        public static string Hint(MaterialId ore)
        {
            if (!Knows(ore)) return null;
            if (ore == cachedOre && cachedRevision == Localization.Revision && cachedHint != null) return cachedHint;
            cachedOre = ore;
            cachedRevision = Localization.Revision;
            string where = Localization.Text(DepthKey(ore));
            if (ore == MaterialId.CoreMaterial) return cachedHint = Localization.Format("prospect.tipCore", ore.Name(), where);
            int count = OreDistribution.BestBiomes(ore, best);
            string first = count > 0 ? Localization.Text("biome." + best[0]) : "";
            string second = count > 1 ? Localization.Text("biome." + best[1]) : first;
            return cachedHint = Localization.Format("prospect.tip", ore.Name(), where, first, second);
        }

        /// <summary>Ores that are rich in a biome, richest first, into a buffer; returns the count.</summary>
        public static int RichOres(SurfaceBiome biome, MaterialId[] buffer)
        {
            int count = 0;
            foreach (var ore in OreDistribution.Ores)
            {
                float value = OreDistribution.Abundance(biome, ore);
                if (value < RichAbundance) continue;
                int at = count < buffer.Length ? count : buffer.Length;
                while (at > 0 && OreDistribution.Abundance(biome, buffer[at - 1]) < value) at--;
                if (at >= buffer.Length) continue;
                for (int k = System.Math.Min(count, buffer.Length - 1); k > at; k--) buffer[k] = buffer[k - 1];
                buffer[at] = ore;
                if (count < buffer.Length) count++;
            }
            return count;
        }

        /// <summary>"Crystal steppe · rich in crystal and quartz" (or "balanced deposits").</summary>
        public static string BiomeLine(SurfaceBiome biome)
        {
            string name = Localization.Text("biome." + biome);
            int count = RichOres(biome, rich);
            if (count == 0) return Localization.Format("prospect.biomeBalanced", name);
            string ores = rich[0].Name();
            for (int i = 1; i < count; i++) ores += (i == count - 1 ? Localization.Text("prospect.and") : ", ") + rich[i].Name();
            return Localization.Format("prospect.biome", name, ores);
        }

        /// <summary>Toast when the player first reaches a layer (sediment, basalt, deep rock, core shell); null otherwise.</summary>
        public static string LayerLine(Stratum layer) => layer switch
        {
            Stratum.Sediment => Localization.Text("prospect.layer.Sediment"),
            Stratum.Basalt => Localization.Text("prospect.layer.Basalt"),
            Stratum.Deep => Localization.Text("prospect.layer.Deep"),
            Stratum.CoreShell => Localization.Text("prospect.layer.CoreShell"),
            _ => null
        };

        /// <summary>Toast at a glowing ore sign: which ore lies how deep below it.</summary>
        public static string SignLine(MaterialId ore, float depth) => Localization.Format("prospect.sign", ore.Name(), depth);

        /// <summary>
        /// The ore the guidance should explain: the first ore of the current contract that is still missing and that the
        /// player has never had (none carried, none in its container, none ever delivered). None otherwise.
        /// Allocation-free (index loop over the requirements).
        /// </summary>
        public static MaterialId Prospect(EarthFreight freight, HarvestInventory pack)
        {
            var contract = freight?.Contracts.Current;
            if (contract == null) return MaterialId.None;
            var requirements = contract.Requirements;
            for (int i = 0; i < requirements.Count; i++)
            {
                var material = requirements[i].Material;
                if (!OreBearing.IsOre(material) && material != MaterialId.CoreMaterial) continue;
                if (!Knows(material) || freight.NeededForContract(material) <= 0) continue;
                if (freight.Delivered(material) > 0 || (pack != null && pack.AmountOf(material) > 0)) continue;
                var bin = freight.Program.IndexOf(material) >= 0 ? freight.Container(material) : null;
                if (bin != null && bin.AmountOf(material) > 0) continue;
                return material;
            }
            return MaterialId.None;
        }
    }
}
