using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>
    /// Physics layer of the voxel terrain chunks. Placement probes only this layer, overlap tests everything else.
    /// Falls back to Default (and "all layers") if the project has no "Terrain" layer. The masks are resolved once
    /// (no <see cref="LayerMask.NameToLayer"/> per access, B-20).
    /// </summary>
    public static class GroundLayer
    {
        public const string Name = "Terrain";
        private static int layer = -2;
        private static int groundMask, blockerMask;
        private static bool masks;

        public static int Layer
        {
            get
            {
                if (layer == -2) layer = LayerMask.NameToLayer(Name);
                return Mathf.Max(0, layer);
            }
        }

        /// <summary>Ray mask for ground probes: only terrain if the layer exists, else everything.</summary>
        public static int GroundMask
        {
            get
            {
                Resolve();
                return groundMask;
            }
        }

        /// <summary>
        /// Overlap mask for placement: everything but terrain and the see-through layers (Ignore Raycast with the heavy
        /// vehicles, Machine with the giant robots).
        /// </summary>
        public static int BlockerMask
        {
            get
            {
                Resolve();
                return blockerMask;
            }
        }

        private static void Resolve()
        {
            if (masks) return;
            int terrain = LayerMask.NameToLayer(Name) > 0 ? 1 << Layer : 0;
            groundMask = terrain != 0 ? terrain : ~0;
            blockerMask = ~(terrain | PhysicsLayers.SeeThrough);
            masks = true;
        }
    }
}
