using System;
using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// The beds of seas and lakes: kelp forests in winding bands at medium depth, coral reefs on slopes and in the shallows
    /// with anemones, sponges, tube worms and shells round them, a few gardens of tube worms in the deep and bare sand in
    /// between. Depth is always counted from the original water line of the body, so the plants stand where they stood when
    /// the water has been pumped away. The rule only uses slots deeper than <see cref="SeabedDepth"/>, where the land never
    /// grows anything, and draws from a hash of its own.
    /// </summary>
    public static partial class FloraField
    {
        /// <summary>Metres below the original water line at which the sea floor begins to carry plants (reeds and mangroves end well above).</summary>
        public const float SeabedDepth = 1.6f;
        /// <summary>Metres of water that stay over the tallest leaf of the untouched sea.</summary>
        public const float SeabedCover = .4f;
        /// <summary>Plants per square metre inside a kelp forest, of big corals on a reef, and of small life on it.</summary>
        private const float KelpDensity = .09f, CoralDensity = .075f, ReefLife = .4f, KelpFloor = .07f, DeepLife = .16f;
        /// <summary>Upper bounds of the densities above: a slot whose draw lies beyond needs no look at the ground.</summary>
        private const float MostTall = .12f, MostSmall = ReefLife;
        private const uint SeabedSalt = 0x5EABED01u;

        /// <summary>True for the species only this rule plants (<see cref="FloraTraits.Underwater"/>).</summary>
        public static bool OfTheSeabed(int species) =>
            species >= (int)FloraSpecies.Kelp_Giant && species <= (int)FloraSpecies.Shell_Spire;

        private static readonly float[] KelpMix = SeaMix((FloraSpecies.Kelp_Giant, 1)),
            FanMix = SeaMix((FloraSpecies.Coral_Fan, 5), (FloraSpecies.Coral_Organ, 1)),
            OrganMix = SeaMix((FloraSpecies.Coral_Organ, 4), (FloraSpecies.Coral_Fan, 1)),
            BrightMix = SeaMix((FloraSpecies.Anemone_Giant, 5), (FloraSpecies.Sponge_Vase, 2), (FloraSpecies.Shell_Spire, 1), (FloraSpecies.Tubeworm_Cluster, 1)),
            DimMix = SeaMix((FloraSpecies.Sponge_Vase, 4), (FloraSpecies.Tubeworm_Cluster, 3), (FloraSpecies.Anemone_Giant, 1), (FloraSpecies.Shell_Spire, 1)),
            KelpFloorMix = SeaMix((FloraSpecies.Shell_Spire, 3), (FloraSpecies.Sponge_Vase, 2), (FloraSpecies.Anemone_Giant, 1)),
            DeepMix = SeaMix((FloraSpecies.Tubeworm_Cluster, 5), (FloraSpecies.Sponge_Vase, 2), (FloraSpecies.Shell_Spire, 1));

        private static float[] SeaMix(params (FloraSpecies species, float weight)[] rows)
        {
            var mix = new float[SpeciesCount];
            foreach (var (species, weight) in rows) mix[(int)species] = weight;
            return mix;
        }

        // Scratch of one call like the trunks of the land, and kept apart from them: nothing under water moves a plant on land.
        [ThreadStatic] private static Vector4[] stalks;

        private static void ClearSeabed()
        {
            stalks ??= new Vector4[TreeSlots * TreeSlots];
            Array.Clear(stalks, 0, stalks.Length);
        }

        /// <summary>
        /// One slot on the bed of a sea or lake. True if the slot was decided here (<paramref name="plant"/> has a scale of 0
        /// when it stays bare). False = shallow water, land, or a draw no density reaches; the rule of the land goes on, which
        /// plants nothing in deep water.
        /// </summary>
        private static bool OnSeabed(FloraMap map, int sector, int slot, bool tree, int sx, int sy, Vector3 up, float area, out PlantInfo plant)
        {
            plant = default;
            uint random = Hash(map.Seed ^ SeabedSalt, sector, slot);
            float chance = Next(ref random);
            if (chance >= (tree ? MostTall : MostSmall) * area) return false;
            var field = map.Ground;
            int body = field.WaterBodyAt(up);
            if (body < 0) return false;
            float ground = field.SurfaceRadius(up), depth = field.LevelOf(body) - ground;
            if (depth < SeabedDepth) return false;

            float slope = Slope(field, up, ground, out Vector3 normal);
            if (slope > (tree ? TreeSlope : UnderSlope)) return true;
            Vector3 flat = up * field.Radius;
            float kelp = KelpForest(flat, depth, map.Seed), reef = Reef(flat, depth, slope, map.Seed, out float fringe);
            float wanted, pick = Next(ref random);
            float[] mix;
            if (tree)
            {
                // Where a reef reaches into a kelp forest the corals take over.
                float corals = CoralDensity * reef, stems = KelpDensity * kelp * (1 - reef);
                wanted = corals + stems;
                if (pick * wanted < stems) mix = KelpMix;
                else mix = Noise(flat, 9, 113, map.Seed) < .5f ? FanMix : OrganMix;
            }
            else
            {
                float life = ReefLife * fringe, floor = KelpFloor * kelp, deep = DeepLife * DeepGarden(flat, depth, map.Seed);
                wanted = Mathf.Max(life, Mathf.Max(floor, deep));
                mix = life >= wanted ? depth < 8 ? BrightMix : DimMix : floor >= wanted ? KelpFloorMix : DeepMix;
            }
            if (chance >= wanted * area) return true;
            int species = Pick(map.Traits, mix, Next(ref random));
            if (species < 0) return true;
            Vector3 foot = up * ground;
            if (Cleared(map, foot)) return true;

            var traits = map.Traits[species];
            float size = Next(ref random), yaw = Next(ref random) * 360, leanX = Next(ref random) - .5f, leanZ = Next(ref random) - .5f;
            int variant = (int)(Next(ref random) * Variants) % Variants;
            // Nothing sticks out of the untouched water: towards the shore only the shorter variants and sizes are left.
            int tries = 0;
            for (; tries < Variants && traits.HeightOf(variant) * traits.MinScale > depth - SeabedCover; tries++) variant = (variant + 1) % Variants;
            if (tries == Variants) return true;
            float scale = Mathf.Min(Mathf.Lerp(traits.MinScale, traits.MaxScale, size), (depth - SeabedCover) / traits.HeightOf(variant));
            float radius = traits.TrunkRadius * scale;
            if (traits.Blocks && (map.OnTrail(sector, up, TrailHalf + radius) || map.NearSpot(sector, foot, SpotClearing + radius))) return true;
            bool kelpStem = species == (int)FloraSpecies.Kelp_Giant;
            if (tree)
            {
                if (!Apart(stalks, foot, radius, sx, sy, 1, kelpStem ? .5f : 1.2f)) return true;
                stalks[slot] = new Vector4(foot.x, foot.y, foot.z, Mathf.Max(radius, .01f));
            }
            else if (!Apart(stalks, foot, radius, sx * TreeSlots / UnderSlots, sy * TreeSlots / UnderSlots, 1, .1f)) return true;
            if (field.Density(foot - up * .6f) <= 0) return true;

            // Kelp rises straight to the light, corals and small life lean out of the slope they sit on.
            Vector3 grow = kelpStem ? up : Vector3.Lerp(up, normal, tree ? .3f : .5f);
            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            grow = (grow + (side * leanX + Vector3.Cross(up, side) * leanZ) * (tree ? .1f : .22f)).normalized;
            plant = new PlantInfo
            {
                Id = new PlantId(sector, slot), Species = species, Position = foot - up * Mathf.Min(.4f, .04f + radius * slope), Up = grow,
                Scale = scale, Radius = radius, Height = traits.HeightOf(variant) * scale, Blocks = traits.Blocks, Solid = traits.Blocks,
                Yield = Mathf.Lerp(traits.MinYield, traits.MaxYield, size), Toughness = Mathf.Lerp(traits.MinToughness, traits.MaxToughness, size),
                Variant = (byte)variant, Yaw = yaw
            };
            return true;
        }

        /// <summary>0..1: bands that wind along the contour of a wide noise field, torn into groves, at medium depth.</summary>
        private static float KelpForest(Vector3 flat, float depth, uint seed)
        {
            float window = Mathf.InverseLerp(7.5f, 9.5f, depth) * (1 - Mathf.InverseLerp(17, 21, depth));
            if (window <= 0) return 0;
            float band = 1 - Mathf.InverseLerp(.055f, .085f, Mathf.Abs(Noise(flat, 58, 83, seed) - .5f));
            return band <= 0 ? 0 : band * window * Mathf.InverseLerp(.3f, .42f, Noise(flat, 16, 89, seed));
        }

        /// <summary>0..1: reefs, easier on slopes and in the shallows. The fringe reaches a few metres out over the sand.</summary>
        private static float Reef(Vector3 flat, float depth, float slope, uint seed, out float fringe)
        {
            fringe = 0;
            float window = Mathf.InverseLerp(SeabedDepth, 2.6f, depth) * (1 - Mathf.InverseLerp(12, 16, depth));
            if (window <= 0) return 0;
            float value = Noise(flat, 26, 97, seed) + .09f * Mathf.InverseLerp(.15f, .6f, slope) + .05f * (1 - Mathf.InverseLerp(4, 10, depth));
            fringe = window * Mathf.InverseLerp(.6f, .72f, value);
            return window * Mathf.InverseLerp(.66f, .74f, value);
        }

        /// <summary>0..1: small gardens far below the light, fewer and fewer towards the deepest ground.</summary>
        private static float DeepGarden(Vector3 flat, float depth, uint seed)
        {
            float window = Mathf.InverseLerp(10, 14, depth) * Mathf.Lerp(1, .45f, Mathf.InverseLerp(18, 26, depth));
            return window <= 0 ? 0 : window * Mathf.InverseLerp(.68f, .78f, Noise(flat, 17, 101, seed));
        }
    }
}
