using System;
using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// Plant species; the names are the file and mesh names of the Blender kit (Tools/Blender/pflanzen). The values are the
    /// row numbers of <see cref="FloraCatalog"/>: append only.
    /// </summary>
    public enum FloraSpecies
    {
        Tree_Umbrella, Tree_Bulb, Tree_Spiral, Shroom_Giant, Shroom_Tower, Shroom_Shelf, Mangrove, Vine_Arch,
        Fern_Giant, Bush_Broadleaf, Flower_Panicle, Thicket_Thorn, Pod_Glow, Log_Fallen, Sapling, Reed_Clump,
        // The sea floor (Kelp_Giant to Shell_Spire, FloraTraits.Underwater): below the original water line only.
        Kelp_Giant, Coral_Fan, Coral_Organ, Anemone_Giant, Sponge_Vase, Tubeworm_Cluster, Shell_Spire
    }

    /// <summary>
    /// Stored in the catalog asset: append only. Everything but Bush is drawn, felled and spared like a tree, so kelp and the
    /// big corals are trees and what grows round them is bush.
    /// </summary>
    public enum FloraCategory { Tree, Shroom, Vine, Bush, Log }

    /// <summary>One upright collision capsule of a variant (model space, metres, foot at y = 0).</summary>
    [Serializable]
    public struct FloraCapsule
    {
        public int Variant;
        public float X, Z, Radius, Height;
    }

    /// <summary>
    /// Measures and rules of one species (pure data). Measures come from the kit's manifests and meshes
    /// (Editor/FloraImport), yield and toughness are tuned in <see cref="FloraCatalog"/>.
    /// </summary>
    [Serializable]
    public struct FloraTraits
    {
        public FloraSpecies Species;
        public FloraCategory Category;
        [Tooltip("Meshes vorhanden; fehlende Arten wachsen nicht.")]
        public bool Available;
        [Tooltip("Höhe je Variante bei Maßstab 1 (m).")]
        public float[] Heights;
        [Tooltip("Stamm- und Kronenradius bei Maßstab 1 (m).")]
        public float TrunkRadius, CrownRadius;
        [Tooltip("Halbe Länge eines liegenden Stamms entlang seiner Achse (m, nur Totholz) und ob sie entlang x liegt.")]
        public float LyingHalf;
        public bool LiesAlongX;
        [Tooltip("Kollisionskapseln je Variante aus dem Manifest; leer = eine Kapsel um den Stamm.")]
        public FloraCapsule[] Capsules;
        [Tooltip("Steht Körpern im Weg.")]
        public bool Blocks;
        public float MinScale, MaxScale;
        [Tooltip("Biomasse der kleinsten und größten Pflanze (m³).")]
        public float MinYield, MaxYield;
        [Tooltip("Sekunden bis zum Fällen bei Werkzeugtempo 1.")]
        public float MinToughness, MaxToughness;

        /// <summary>Tall plants drawn to the far limit and never trampled: trees, giant mushrooms, vines, fallen logs, kelp and big corals.</summary>
        public bool IsTree => Category != FloraCategory.Bush;

        /// <summary>Grows on the bed of seas and lakes, and stays there when the water is pumped away.</summary>
        public bool Underwater => Species >= FloraSpecies.Kelp_Giant && Species <= FloraSpecies.Shell_Spire;

        public float HeightOf(int variant) =>
            Heights != null && variant < Heights.Length && Heights[variant] > 0 ? Heights[variant] : 1;

        private static FloraTraits Make(FloraSpecies species, FloraCategory category, float low, float high, float trunk, float crown,
            bool blocks, float minYield, float maxYield, float minTough, float maxTough)
        {
            var heights = new float[FloraField.Variants];
            for (int v = 0; v < heights.Length; v++) heights[v] = Mathf.Lerp(low, high, (v + .5f) / heights.Length);
            return new FloraTraits
            {
                Species = species, Category = category, Available = true, Heights = heights, TrunkRadius = trunk, CrownRadius = crown,
                Blocks = blocks, MinScale = .85f, MaxScale = 1.18f, MinYield = minYield, MaxYield = maxYield,
                MinToughness = minTough, MaxToughness = maxTough,
                LyingHalf = category == FloraCategory.Log ? 2.6f : 0, LiesAlongX = true
            };
        }

        /// <summary>The design values of every species (contract 3.1); the importer starts from them, tests use them as they are.</summary>
        public static FloraTraits[] Defaults() => new[]
        {
            Make(FloraSpecies.Tree_Umbrella, FloraCategory.Tree, 9, 14, .45f, 4.5f, true, .35f, .5f, 2.2f, 3f),
            Make(FloraSpecies.Tree_Bulb, FloraCategory.Tree, 6, 9, .5f, 2.8f, true, .28f, .4f, 1.9f, 2.6f),
            Make(FloraSpecies.Tree_Spiral, FloraCategory.Tree, 8, 12, .4f, 2.6f, true, .28f, .42f, 1.9f, 2.7f),
            Make(FloraSpecies.Shroom_Giant, FloraCategory.Shroom, 5, 8, .45f, 2.8f, true, .25f, .38f, 1.6f, 2.3f),
            Make(FloraSpecies.Shroom_Tower, FloraCategory.Shroom, 6, 10, .45f, 2.2f, true, .27f, .4f, 1.7f, 2.4f),
            Make(FloraSpecies.Shroom_Shelf, FloraCategory.Shroom, 2, 4, .4f, 1.3f, true, .2f, .26f, 1.5f, 1.8f),
            Make(FloraSpecies.Mangrove, FloraCategory.Tree, 5, 7, .55f, 2.8f, true, .25f, .36f, 1.7f, 2.4f),
            Make(FloraSpecies.Vine_Arch, FloraCategory.Vine, 3, 4.5f, .35f, 2.6f, true, .2f, .3f, 1.5f, 2f),
            Make(FloraSpecies.Fern_Giant, FloraCategory.Bush, 1.5f, 2.5f, .15f, 1.2f, false, .02f, .035f, .3f, .4f),
            Make(FloraSpecies.Bush_Broadleaf, FloraCategory.Bush, 1.2f, 2f, .2f, 1f, false, .025f, .04f, .35f, .5f),
            Make(FloraSpecies.Flower_Panicle, FloraCategory.Bush, 1.5f, 2.5f, .12f, .7f, false, .02f, .03f, .3f, .4f),
            Make(FloraSpecies.Thicket_Thorn, FloraCategory.Bush, 2f, 3f, .75f, 1.3f, true, .035f, .05f, .5f, .6f),
            Make(FloraSpecies.Pod_Glow, FloraCategory.Bush, .8f, 1.5f, .2f, .6f, false, .02f, .035f, .3f, .4f),
            Make(FloraSpecies.Log_Fallen, FloraCategory.Log, .8f, 1.3f, .45f, 2.6f, true, .2f, .32f, 1.5f, 2.2f),
            Make(FloraSpecies.Sapling, FloraCategory.Bush, 2f, 4f, .12f, .9f, false, .03f, .05f, .4f, .6f),
            Make(FloraSpecies.Reed_Clump, FloraCategory.Bush, 1.5f, 2.5f, .25f, .8f, false, .02f, .03f, .3f, .4f),
            Make(FloraSpecies.Kelp_Giant, FloraCategory.Tree, 9, 15, .5f, 2.2f, true, .3f, .45f, 1.8f, 2.6f),
            Make(FloraSpecies.Coral_Fan, FloraCategory.Tree, 4, 7, .45f, 2.4f, true, .22f, .34f, 1.7f, 2.4f),
            Make(FloraSpecies.Coral_Organ, FloraCategory.Tree, 3, 6, .9f, 1.6f, true, .24f, .36f, 1.9f, 2.6f),
            Make(FloraSpecies.Anemone_Giant, FloraCategory.Bush, 1.2f, 2.2f, .4f, .9f, false, .025f, .04f, .3f, .45f),
            Make(FloraSpecies.Sponge_Vase, FloraCategory.Bush, 1f, 2f, .35f, .7f, false, .025f, .04f, .35f, .5f),
            Make(FloraSpecies.Tubeworm_Cluster, FloraCategory.Bush, 1f, 2f, .35f, .7f, false, .02f, .035f, .3f, .45f),
            Make(FloraSpecies.Shell_Spire, FloraCategory.Bush, .8f, 1.6f, .35f, .6f, true, .02f, .035f, .5f, .6f),
        };
    }
}
