using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// Marks a collider aboard the station for the interaction ray: the desk it belongs to and, on the tool wall, the
    /// place of the mount (0 … <see cref="StationLayout.ToolPlaces"/> - 1, else -1). Purchases run through EarthMining.
    /// </summary>
    public sealed class StationSpot : MonoBehaviour
    {
        public StationDesk Desk;
        public int Place = -1;

        public static StationSpot Create(Transform parent, string name, StationDesk desk, int place, Pose local, Vector3 centre, Vector3 size)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetLocalPositionAndRotation(local.position, local.rotation);
            var box = root.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
            var spot = root.AddComponent<StationSpot>();
            spot.Desk = desk;
            spot.Place = place;
            return spot;
        }
    }
}
