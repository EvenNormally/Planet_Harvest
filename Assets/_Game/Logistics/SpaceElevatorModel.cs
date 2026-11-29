using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>Space elevator v3 (BlenderExports/SpaceElevator): import scale and part names.</summary>
    public static class SpaceElevatorModel
    {
        /// <summary>Uniform import scale of the Blender model on the 48 m planet (ENTSCHEIDUNGEN.md #2).</summary>
        public const float Scale = .55f;
        /// <summary>FBX base name below Art/Models/Base (LODs append _LOD1/_LOD2).</summary>
        public const string AssetName = "SpaceElevator_v3";

        public static bool IsElevatorAsset(string path) => path != null && path.Replace('\\', '/').Contains("/" + AssetName);
    }
}
