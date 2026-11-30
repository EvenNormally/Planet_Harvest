using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Space elevator model (BlenderExports/SpaceElevator): import scale and asset names. Version 4 (large platform,
    /// containers on the deck, beam ports, telescopic legs) is imported at scale 1 on the 120-m planet
    /// (ENTSCHEIDUNGEN.md #70, replaces #2); the version 3 assets stay importable at their old scale.
    /// </summary>
    public static class SpaceElevatorModel
    {
        /// <summary>Uniform import scale of the current model.</summary>
        public const float Scale = 1f;
        /// <summary>FBX base name below Art/Models/Base (LODs append _LOD1/_LOD2).</summary>
        public const string AssetName = "SpaceElevator_v4";
        /// <summary>The previous model on the 48-m planet (ENTSCHEIDUNGEN.md #2), kept for history.</summary>
        public const string LegacyAssetName = "SpaceElevator_v3";
        public const float LegacyScale = .55f;

        public static bool IsElevatorAsset(string path) => path != null &&
            (path.Replace('\\', '/').Contains("/" + AssetName) || path.Replace('\\', '/').Contains("/" + LegacyAssetName));

        /// <summary>Import scale of an elevator asset path.</summary>
        public static float ScaleFor(string path) =>
            path != null && path.Replace('\\', '/').Contains("/" + LegacyAssetName) ? LegacyScale : Scale;
    }
}
