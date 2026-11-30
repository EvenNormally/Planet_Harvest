using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>Keeps a world-space label facing the active camera (hopper filter labels); no allocation per frame.</summary>
    public sealed class Billboard : MonoBehaviour
    {
        private Camera view;

        private void LateUpdate()
        {
            if (!view || !view.isActiveAndEnabled) view = Camera.main;
            if (!view) return;
            Vector3 away = transform.position - view.transform.position;
            if (away.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(away, view.transform.up);
        }
    }
}
