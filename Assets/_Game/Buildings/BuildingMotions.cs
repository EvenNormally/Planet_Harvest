using PlanetHarvest.Art;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Movement tables of the buildings (ENTSCHEIDUNGEN.md #248): which model part answers which signal of
    /// <see cref="BuildingRig"/>. Part names and directions come from the manifests in Tools/Blender/gebaeude/manifest.
    /// </summary>
    public static class BuildingMotions
    {
        /// <summary>Table of a kind, or null while its model has no movements of its own.</summary>
        public static MoveSpec[] Of(BuildingKind kind) => null;
    }
}
