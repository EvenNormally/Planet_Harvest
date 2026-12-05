using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Models of the grid buildings and of the construction kit (Tools/Blender/buildings/models_buildings.py), looked up
    /// by model name ("Building_Workshop", "Kit_Floor" …). Filled by "Planet Harvest/Modelle/Gebäudemodelle importieren".
    /// The models carry their collider proxies (COL_*) as real colliders and their named points as child transforms.
    /// Every user keeps a primitive fallback, so an empty set never breaks gameplay or tests.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Gebäudemodelle")]
    public sealed class BuildingModelSet : ScriptableObject
    {
        /// <summary>Name prefix of collider proxies in the models.</summary>
        public const string ColliderPrefix = "COL_";

        [SerializeField] private GameObject[] models = new GameObject[0];
        private Dictionary<string, GameObject> byName;

        public IReadOnlyList<GameObject> Models => models;

        /// <summary>The model with this name, or null.</summary>
        public GameObject Find(string model)
        {
            if (string.IsNullOrEmpty(model)) return null;
            if (byName == null)
            {
                byName = new Dictionary<string, GameObject>();
                foreach (var entry in models) if (entry) byName[entry.name] = entry;
            }
            return byName.TryGetValue(model, out var found) ? found : null;
        }

        public void Assign(GameObject[] list)
        {
            models = list ?? new GameObject[0];
            byName = null;
        }

        private void OnEnable() => byName = null;

        /// <summary>
        /// Instantiates a model under a parent on the shared finish. With <paramref name="colliders"/> the collider
        /// proxies stay (scene objects); without, the proxy objects are removed (ghosts, icons). Null without a model.
        /// </summary>
        public Transform Spawn(string model, Transform parent, Material finish, bool colliders)
        {
            var prefab = Find(model);
            if (!prefab) return null;
            var instance = ModelLibrary.Spawn(prefab, parent, finish, true);
            if (!colliders) StripColliders(instance);
            return instance;
        }

        /// <summary>Removes every collider proxy object and every other collider below a model root (edit and play mode).</summary>
        public static void StripColliders(Transform root)
        {
            if (!root) return;
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = all.Length - 1; i >= 0; i--)
            {
                var child = all[i];
                if (!child || child == root) continue;
                if (child.name.StartsWith(ColliderPrefix, System.StringComparison.Ordinal))
                {
                    child.gameObject.SetActive(false);
                    Discard(child.gameObject);
                }
            }
            foreach (var collider in root.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
                Discard(collider);
            }
        }

        private static void Discard(Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}
