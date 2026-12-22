using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Model of the base on the planet: import scale and asset names. The orbital cannon (Tools/Blender/kanone,
    /// ENTSCHEIDUNGEN.md #362) is imported at scale 1 and keeps the part names and measures of the space elevator v4 it
    /// replaced (platform, plots, ports, legs, ramps, teleporter balcony); the class keeps its name for that reason.
    /// The first elevator model stays importable at its scale.
    /// </summary>
    public static class SpaceElevatorModel
    {
        /// <summary>Uniform import scale of the current model.</summary>
        public const float Scale = 1f;
        /// <summary>FBX base name below Art/Models/Base (LODs append _LOD1/_LOD2).</summary>
        public const string AssetName = "OrbitalCannon_v1";
        /// <summary>The model on the 48-m planet (ENTSCHEIDUNGEN.md #2), kept for history.</summary>
        public const string LegacyAssetName = "SpaceElevator_v3";
        public const float LegacyScale = .55f;

        public static bool IsElevatorAsset(string path)
        {
            if (path == null) return false;
            path = path.Replace('\\', '/');
            return path.Contains("/" + AssetName) || path.Contains("/" + LegacyAssetName);
        }

        /// <summary>Import scale of an elevator asset path.</summary>
        public static float ScaleFor(string path) =>
            path != null && path.Replace('\\', '/').Contains("/" + LegacyAssetName) ? LegacyScale : Scale;
    }
}
