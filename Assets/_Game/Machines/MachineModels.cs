using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>Fits Blender models of large machines to a target size (the exports have arbitrary scale).</summary>
    internal static class MachineModels
    {
        /// <summary>
        /// Spawns a model under <paramref name="parent"/> and scales it uniformly to fit <paramref name="size"/>
        /// (x width, y height, z length), foot on the parent origin. <paramref name="bounds"/> is the fitted box in
        /// parent space (the requested box when no model is assigned). Returns null without a model.
        /// </summary>
        public static Transform SpawnFitted(ModelLibrary models, GameModel model, Transform parent, Material finish, Vector3 size,
            out Bounds bounds)
        {
            bounds = new Bounds(Vector3.up * size.y * .5f, size);
            var instance = models ? models.Spawn(model, parent, finish) : null;
            if (!instance) return null;
            var renderers = instance.GetComponentsInChildren<Renderer>();
            bool any = false;
            var measured = new Bounds();
            foreach (var renderer in renderers)
            {
                var b = renderer.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var corner = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                    var local = parent.InverseTransformPoint(corner);
                    if (!any) { measured = new Bounds(local, Vector3.zero); any = true; }
                    else measured.Encapsulate(local);
                }
            }
            if (!any || measured.size.x < 1e-4f || measured.size.y < 1e-4f || measured.size.z < 1e-4f) return instance;
            float scale = Mathf.Min(size.x / measured.size.x, Mathf.Min(size.y / measured.size.y, size.z / measured.size.z));
            Vector3 origin = instance.localPosition;
            Vector3 foot = new Vector3(measured.center.x, measured.min.y, measured.center.z);
            instance.localScale *= scale;
            instance.localPosition = -(foot - origin) * scale;
            bounds = new Bounds(Vector3.up * measured.size.y * scale * .5f, measured.size * scale);
            return instance;
        }
    }
}
