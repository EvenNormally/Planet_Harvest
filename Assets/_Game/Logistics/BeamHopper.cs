using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>Marks the hopper collider so the player ray can find it, and names its chain.</summary>
    public sealed class BeamHopper : MonoBehaviour
    {
        public BeamLine Line { get; set; }
    }
}
