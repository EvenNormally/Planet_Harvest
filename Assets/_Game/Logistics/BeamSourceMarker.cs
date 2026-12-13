using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Marks the scene object of a beam source that is not a grid building (robot box …), so the link mode finds it
    /// from a collider hit (<c>GetComponentInParent</c>). Data only.
    /// </summary>
    public sealed class BeamSourceMarker : MonoBehaviour
    {
        public BeamDevice Device { get; set; }
        public int Id { get; set; }
    }
}
