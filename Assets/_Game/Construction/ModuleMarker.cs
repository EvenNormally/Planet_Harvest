using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>
    /// Tag on the root of a construction module's scene object (<c>Modul:&lt;id&gt;</c>): the colliders are children of the
    /// model, so aiming, removing and the build preview find the module id through <c>GetComponentInParent</c>.
    /// </summary>
    public sealed class ModuleMarker : MonoBehaviour
    {
        public int Id { get; internal set; }
    }
}
