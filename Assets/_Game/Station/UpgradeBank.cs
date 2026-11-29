using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The upgrade bank aboard the station: the only place where tools, upgrades, vehicles and machines are bought.
    /// The component marks its collider for the interaction ray; purchases run through EarthMining (host decides).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class UpgradeBank : MonoBehaviour
    {
        /// <summary>Host check for guest purchases: squared distance (station-local metres) to the bank.</summary>
        public const float ReachSquared = 25;
        private Transform hologram, lamp;
        private float pulse;

        public void Bind(Transform model)
        {
            hologram = Art.ModelLibrary.Find(model, "Hologramm");
            lamp = Art.ModelLibrary.Find(model, "Statusleuchte");
            var box = GetComponent<BoxCollider>();
            box.center = new Vector3(0, 1.1f, .25f);
            box.size = new Vector3(3.4f, 2.2f, 1.4f);
        }

        /// <summary>Short celebration after a purchase.</summary>
        public void Celebrate() => pulse = 1;

        private void Update()
        {
            pulse = Mathf.Max(0, pulse - Time.deltaTime);
            if (hologram)
            {
                hologram.localRotation = Quaternion.Euler(0, Time.time * (45 + 400 * pulse), 0);
                hologram.localScale = Vector3.one * (1 + .5f * pulse);
            }
            if (lamp) lamp.localScale = Vector3.one * (1 + .2f * Mathf.Sin(Time.time * 2.4f) + pulse);
        }
    }
}
