using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>
    /// Physics layer of the voxel terrain chunks. Placement probes only this layer, overlap tests everything else.
    /// Falls back to Default (and "all layers") if the project has no "Terrain" layer.
    /// </summary>
    public static class GroundLayer
    {
        public const string Name = "Terrain";
        private static int layer = -2;

        public static int Layer
        {
            get
            {
                if (layer == -2) layer = LayerMask.NameToLayer(Name);
                return Mathf.Max(0, layer);
            }
        }

        /// <summary>Ray mask for ground probes: only terrain if the layer exists, else everything.</summary>
        public static int GroundMask => LayerMask.NameToLayer(Name) > 0 ? 1 << Layer : ~0;

        /// <summary>Overlap mask for placement: everything but terrain and Ignore Raycast.</summary>
        public static int BlockerMask => ~((LayerMask.NameToLayer(Name) > 0 ? 1 << Layer : 0) | (1 << 2));
    }
}
