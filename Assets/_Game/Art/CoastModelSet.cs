using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Prefabs of the coast civilisation (harbour city, lock city, high town), looked up by the model names the baked
    /// world stores in its structure list. Filled by "Planet Harvest/Modelle/Küstenstädte importieren".
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Küstenmodelle")]
    public sealed class CoastModelSet : ScriptableObject
    {
        [SerializeField] private GameObject[] prefabs = new GameObject[0];
        private Dictionary<string, GameObject> byName;

        public IReadOnlyList<GameObject> Prefabs => prefabs;

        public GameObject Find(string model)
        {
            if (byName == null)
            {
                byName = new Dictionary<string, GameObject>();
                foreach (var prefab in prefabs) if (prefab) byName[prefab.name] = prefab;
            }
            return byName.TryGetValue(model, out var found) ? found : null;
        }

        public void Assign(GameObject[] list)
        {
            prefabs = list;
            byName = null;
        }
    }
}
