using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Fun
{
    /// <summary>Finds the anchors and moving parts of a furniture model by the names of the model contract.</summary>
    public static class FunParts
    {
        /// <summary>The first transform below <paramref name="root"/> called <paramref name="name"/> (null = none).</summary>
        public static Transform Find(Transform root, string name)
        {
            if (!root) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found) return found;
            }
            return null;
        }

        /// <summary>
        /// Every transform that is the part <paramref name="name"/>: the part itself and its copies in the lower detail
        /// levels (<c>name_LOD1</c>, <c>name_LOD2</c>), so a moving part moves in every level.
        /// </summary>
        public static void All(Transform root, string name, List<Transform> into)
        {
            if (!root) return;
            string own = root.name;
            if (own == name || (own.Length > name.Length && own.StartsWith(name, System.StringComparison.Ordinal) &&
                                own.IndexOf("_LOD", name.Length, System.StringComparison.Ordinal) == name.Length))
                into.Add(root);
            for (int i = 0; i < root.childCount; i++) All(root.GetChild(i), name, into);
        }
    }
}
