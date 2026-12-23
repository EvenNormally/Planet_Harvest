using System;
using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// Meshes, material and rules of every plant species, filled by "Planet Harvest/Modelle/Flora importieren"
    /// (Editor/FloraImport) and referenced by <c>ModelLibrary.Flora</c>. The reference to the material also carries the
    /// shader and its instancing variants into the player build.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Flora-Katalog")]
    public sealed class FloraCatalog : ScriptableObject
    {
        /// <summary>Meshes of one species: six variants at every level, so a plant keeps its shape and colour.</summary>
        [Serializable]
        public sealed class Entry
        {
            public FloraTraits Traits;
            [Tooltip("<Art>_V1__L0 … V6")] public Mesh[] Near = new Mesh[0];
            [Tooltip("<Art>_V1__L1 … V6")] public Mesh[] Middle = new Mesh[0];
            [Tooltip("<Art>_V1__L2 … V6")] public Mesh[] Far = new Mesh[0];
            [Tooltip("Farbe der Blattwolke beim Fällen.")] public Color Leaf = new Color(.45f, .72f, .30f);

            /// <summary>Mesh of a variant and level (0 near, 1 middle, 2 far); falls back to the nearest one that exists.</summary>
            public Mesh MeshOf(int variant, int level)
            {
                for (int l = level; l >= 0; l--)
                {
                    var set = l == 0 ? Near : l == 1 ? Middle : Far;
                    if (set == null || set.Length == 0) continue;
                    var mesh = set[variant % set.Length];
                    if (mesh) return mesh;
                }
                return null;
            }

            /// <summary>Number of different meshes at a level.</summary>
            public int Shapes(int level)
            {
                var set = level == 0 ? Near : level == 1 ? Middle : Far;
                return set == null || set.Length == 0 ? level == 0 ? 0 : Shapes(level - 1) : set.Length;
            }
        }

        [SerializeField] private Material material;
        [SerializeField] private Entry[] entries = new Entry[0];

        public Material Material => material;
        public Entry[] Entries => entries;

        /// <summary>The row of a species, or null.</summary>
        public Entry Find(FloraSpecies species)
        {
            foreach (var entry in entries) if (entry != null && entry.Traits.Species == species) return entry;
            return null;
        }

        /// <summary>Rules for <see cref="FloraMap"/>: species without meshes are marked as not available.</summary>
        public FloraTraits[] CreateTraits()
        {
            var traits = FloraTraits.Defaults();
            for (int i = 0; i < traits.Length; i++)
            {
                var entry = Find(traits[i].Species);
                if (entry != null) traits[i] = entry.Traits;
                traits[i].Available = entry != null && entry.MeshOf(0, 0);
            }
            return traits;
        }

        /// <summary>True once at least one species has meshes and the material is set.</summary>
        public bool IsReady
        {
            get
            {
                if (!material) return false;
                foreach (var entry in entries) if (entry != null && entry.MeshOf(0, 0)) return true;
                return false;
            }
        }

        public void Assign(Material shared, Entry[] rows)
        {
            material = shared;
            entries = rows;
        }
    }
}
