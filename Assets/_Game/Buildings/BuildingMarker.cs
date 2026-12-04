using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Tag on the collider of a grid building's scene object: E at the building and the aim hint find the building id
    /// here (<c>EarthMining</c> raycast, <see cref="BuildingRegistry.Use"/>).
    /// </summary>
    public sealed class BuildingMarker : MonoBehaviour
    {
        public int Id { get; internal set; }
    }
}
