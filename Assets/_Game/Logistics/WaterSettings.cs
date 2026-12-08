using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>Reservoir size and pump tuning. Placeholder values for play tests.</summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Wasser und Pumpe")]
    public sealed class WaterSettings : ScriptableObject
    {
        [SerializeField, Range(1, 2000), Tooltip("Wasservolumen des Bergsees in m³")] private int lakeCubicMetres = 60;
        [SerializeField, Range(1, 5000), Tooltip("Nennvolumen jedes weiteren Sees in m³ (Sporensee)")] private int otherLakeCubicMetres = 250;
        [SerializeField, Range(1000, 2000000), Tooltip("Nennvolumen des Meeres in m³ (spielerisch, nicht geometrisch): Vollausbau 3 600 m³/min leert 240 000 m³ in 67 min")]
        private int seaCubicMetres = 240000;
        [SerializeField, Min(0)] private int pumpPrice = 60;
        [SerializeField, Min(0)] private int unlockAfterContracts = 1;
        [SerializeField, Range(.2f, 10)] private float pumpSeconds = 1.5f;
        [SerializeField, Range(1, 40)] private int tankCubicMetres = 10;
        [SerializeField, Range(2, 12)] private float unloadRange = 7;
        [SerializeField, Range(1, 4), Tooltip("Biomasse je geerntete Pflanze in m³")] private int biomassPerPlant = 1;

        public int LakeCubicMetres => lakeCubicMetres;
        public int OtherLakeCubicMetres => otherLakeCubicMetres;
        public int SeaCubicMetres => seaCubicMetres;
        public int PumpPrice => pumpPrice;
        public int UnlockAfterContracts => unlockAfterContracts;
        public float PumpSeconds => pumpSeconds;
        public int TankCubicMetres => tankCubicMetres;
        public float UnloadRange => unloadRange;
        public int BiomassPerPlant => Mathf.Max(1, biomassPerPlant);

        /// <summary>
        /// Nominal volume (m³) of a water body of <c>EarthPlanetField.Lakes</c>: index 0 is the mountain lake, the sea has
        /// its own volume, every other lake the common one.
        /// </summary>
        public int CubicMetresOf(int body, Planets.WaterKind kind) =>
            kind == Planets.WaterKind.Sea ? seaCubicMetres : body == 0 ? lakeCubicMetres : otherLakeCubicMetres;

        /// <summary>Nominal volumes (cm³) of all water bodies of a field, in the order of its lakes.</summary>
        public long[] Capacities(Planets.EarthPlanetField field)
        {
            var result = new long[field.Lakes.Count];
            for (int i = 0; i < result.Length; i++)
                result[i] = CubicMetresOf(i, field.Lakes[i].Kind) * Mining.HarvestInventory.CubicMetre;
            return result;
        }
    }
}
